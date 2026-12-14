using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Travel_Agency_DataBase;

namespace Travel_Agency_Tests.Infrastructure;

// The API on a real PostgreSQL (Testcontainers), migrated once for every test of the collection.
// Tests do not clean the database: each one creates its own data with unique names.
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@tests.com";
    public const string AdminPassword = "admin-password";

    // the image of docker-compose.yml, so the tests need no other download
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder()
        .WithImage("postgres:16")
        .Build();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _database.GetConnectionString());
        builder.UseSetting("Jwt:Issuer", "Travel-Agency-Tests");
        builder.UseSetting("Jwt:Audience", "Travel-Agency-Tests");
        builder.UseSetting("Jwt:Key", "tests-key-tests-key-tests-key-tests-key-tests-key-tests-key-tests-key");
        builder.UseSetting("Admin:User", AdminEmail);
        builder.UseSetting("Admin:Password", AdminPassword);
    }

    public async Task InitializeAsync()
    {
        await _database.StartAsync();

        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<TravelAgencyContext>().Database.MigrateAsync();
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
