using System.Net;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// The endpoints for operating the API: health and documentation.
[Collection(nameof(ApiCollection))]
public class OperationsTests
{
    private readonly Scenario _scenario;

    public OperationsTests(ApiFactory factory)
    {
        _scenario = new Scenario(factory);
    }

    [Fact]
    public async Task The_api_is_healthy_when_it_reaches_the_database()
    {
        var response = await _scenario.Client().GetAsync("health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task The_openapi_document_describes_the_endpoints_and_the_token()
    {
        var response = await _scenario.Client().GetAsync("openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var document = await Scenario.Value(response);
        var paths = document.GetProperty("paths");
        Assert.True(paths.TryGetProperty("/Auth/login", out _));
        Assert.True(paths.TryGetProperty("/ReserveTourist", out _));
        Assert.Equal("bearer", document.GetProperty("components").GetProperty("securitySchemes")
            .GetProperty("Bearer").GetProperty("scheme").GetString());
    }

    [Fact]
    public async Task The_api_reference_is_served()
    {
        var response = await _scenario.Client().GetAsync("scalar");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
