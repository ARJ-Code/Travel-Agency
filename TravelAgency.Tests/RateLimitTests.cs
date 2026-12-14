using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

[Collection(nameof(ApiCollection))]
public class RateLimitTests
{
    private readonly ApiFactory _factory;

    public RateLimitTests(ApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Login_answers_429_over_the_limit()
    {
        // another instance of the API, on the same database, with a limit of 3 per minute
        await using var limited = _factory.WithWebHostBuilder(builder =>
            builder.UseSetting("RateLimiting:Auth:PermitLimit", "3"));
        var client = limited.CreateClient();
        var login = new LoginRequest { Email = $"{Scenario.Unique("nobody")}@tests.com", Password = "password" };

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
            statuses.Add((await client.PostAsJsonAsync("auth/login", login)).StatusCode);

        Assert.Equal([HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.BadRequest,
            HttpStatusCode.TooManyRequests], statuses);
    }

    [Fact]
    public async Task The_other_endpoints_are_not_limited()
    {
        await using var limited = _factory.WithWebHostBuilder(builder =>
            builder.UseSetting("RateLimiting:Auth:PermitLimit", "1"));
        var client = limited.CreateClient();

        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("City?$top=1")).StatusCode);
    }
}
