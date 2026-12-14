using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TravelAgency.Core.Enums;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// The contract that the client relies on: status codes, bodies without an envelope, errors as
// ProblemDetails and CORS.
[Collection(nameof(ApiCollection))]
public class HttpContractTests
{
    private readonly Scenario _scenario;

    public HttpContractTests(ApiFactory factory)
    {
        _scenario = new Scenario(factory);
    }

    [Fact]
    public async Task Creating_answers_201_with_the_id()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var tourist = await _scenario.Tourist();

        var response = await _scenario.Client(tourist).PostAsJsonAsync("Reaction",
            new ReactionRequest { OfferId = offer, ReactionState = ReactionState.Like });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotEqual(Guid.Empty, (await Scenario.Value(response)).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Updating_and_deleting_answer_204_without_a_body()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);

        var response = await _scenario.Client(agency).DeleteAsync($"HotelOffer/{offer}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_list_is_the_array_itself()
    {
        await _scenario.HotelOffer(await _scenario.Agency());

        var response = await _scenario.Client().GetAsync("HotelOffer?$top=5");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(JsonValueKind.Array, (await Scenario.Value(response)).ValueKind);
    }

    [Fact]
    public async Task An_error_is_a_problem_with_the_message_in_detail()
    {
        var response = await _scenario.Client().PostAsJsonAsync("auth/login",
            new LoginRequest { Email = $"{Scenario.Unique("nobody")}@tests.com", Password = "password" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await Scenario.Value(response);
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.Equal("Incorrect email or password", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task A_missing_token_is_also_a_problem()
    {
        var response = await _scenario.Client().PostAsync("auth/renew", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_missing_element_is_not_found()
    {
        var response = await _scenario.Client().GetAsync($"HotelOffer/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task An_invalid_odata_query_is_a_bad_request()
    {
        var response = await _scenario.Client().GetAsync("HotelOffer?$filter=notAProperty eq 1");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("http://localhost:3000", true)]
    [InlineData("https://evil.example.com", false)]
    public async Task Only_the_configured_origins_are_allowed(string origin, bool allowed)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "HotelOffer");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");

        var response = await _scenario.Client().SendAsync(request);

        Assert.Equal(allowed, response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task There_is_one_route_for_each_resource()
    {
        // the OData routes (odata/...) answered the same queries in another format
        var response = await _scenario.Client().GetAsync("odata/HotelOffer");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
