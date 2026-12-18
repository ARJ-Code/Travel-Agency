using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;
using TravelAgency.DataBase;
using TravelAgency.Logic.Core;

namespace TravelAgency.Tests.Infrastructure;

// The API on a real PostgreSQL (Testcontainers), migrated once for every test of the collection.
// Tests do not clean the database: each one creates its own data with unique names.
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@tests.com";
    public const string AdminPassword = "admin-password";
    public const string WebhookSecret = "whsec_tests";

    public FakePaymentGateway Payments => Services.GetRequiredService<FakePaymentGateway>();

    // the image of docker-compose.yml, so the tests need no other download
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder()
        .WithImage("postgres:16")
        .Build();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _database.GetConnectionString());
        builder.UseSetting("Jwt:Issuer", "TravelAgency.Tests");
        builder.UseSetting("Jwt:Audience", "TravelAgency.Tests");
        builder.UseSetting("Jwt:Key", "tests-key-tests-key-tests-key-tests-key-tests-key-tests-key-tests-key");
        builder.UseSetting("Admin:User", AdminEmail);
        builder.UseSetting("Admin:Password", AdminPassword);
        // the tests register many users from the same address; RateLimitTests lowers it
        builder.UseSetting("RateLimiting:Auth:PermitLimit", "100000");
        // the documents of the agencies do not go to Cloudinary
        // payments do not go to Stripe; the webhooks are signed with this secret (Scenario.StripeEvent)
        builder.UseSetting("Stripe:WebhookSecret", WebhookSecret);
        builder.ConfigureTestServices(services =>
        {
            services.AddScoped<IDocumentStorage, FakeDocumentStorage>();
            services.AddSingleton<FakePaymentGateway>();
            services.AddSingleton<IPaymentGateway>(provider => provider.GetRequiredService<FakePaymentGateway>());
        });
    }

    public async Task InitializeAsync()
    {
        await _database.StartAsync();

        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<TravelAgencyContext>().Database.MigrateAsync();
    }

    // a context on a new, empty database of the same server, for tests of the migrations
    public async Task<TravelAgencyContext> EmptyDatabase()
    {
        var name = $"empty_{Guid.NewGuid():N}";
        await using (var connection = new NpgsqlConnection(_database.GetConnectionString()))
        {
            await connection.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {name}", connection);
            await create.ExecuteNonQueryAsync();
        }

        var connectionString = new NpgsqlConnectionStringBuilder(_database.GetConnectionString()) { Database = name };
        return new TravelAgencyContext(new DbContextOptionsBuilder<TravelAgencyContext>()
            .UseNpgsql(connectionString.ConnectionString).Options);
    }

    public async Task WithContext(Func<TravelAgencyContext, Task> action)
    {
        using var scope = Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<TravelAgencyContext>());
    }

    public async Task<T> WithContext<T>(Func<TravelAgencyContext, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<TravelAgencyContext>());
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }
}

[CollectionDefinition(nameof(ApiCollection))]
public class ApiCollection : ICollectionFixture<ApiFactory>;

// keeps nothing: a document gets a unique URL
public class FakeDocumentStorage : IDocumentStorage
{
    public Task<string?> Upload(IFormFile file) =>
        Task.FromResult<string?>($"https://documents.tests.com/{Guid.NewGuid():N}/{file.FileName}");
}
