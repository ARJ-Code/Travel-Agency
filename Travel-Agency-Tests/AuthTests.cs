using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using Travel_Agency_Logic.Request;
using Travel_Agency_Tests.Infrastructure;

namespace Travel_Agency_Tests;

[Collection(nameof(ApiCollection))]
public class AuthTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public AuthTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    [Fact]
    public async Task A_registered_tourist_logs_in()
    {
        var email = $"{Scenario.Unique("tourist")}@tests.com";
        var register = await _scenario.Client().PostAsJsonAsync("auth/register/tourist", new RegisterTouristRequest
        {
            Email = email, Password = "password", Name = "Tourist", UserIdentity = Scenario.Identity()
        });
        Assert.True(register.IsSuccessStatusCode);

        var login = await _scenario.Client().PostAsJsonAsync("auth/login",
            new LoginRequest { Email = email, Password = "password" });

        Assert.True(login.IsSuccessStatusCode);
        var value = await Scenario.Value(login);
        Assert.Equal("Tourist", value.GetProperty("role").GetString());
        Assert.False(string.IsNullOrEmpty(value.GetProperty("token").GetString()));
    }

    [Fact]
    public async Task The_token_authorizes_the_endpoints_of_its_role()
    {
        var tourist = await _scenario.Tourist();

        var renew = await _scenario.Client(tourist).PostAsync("auth/renew", null);

        Assert.True(renew.IsSuccessStatusCode);
    }

    [Fact]
    public async Task An_endpoint_with_a_role_rejects_requests_without_a_token()
    {
        var response = await _scenario.Client().PostAsync("auth/renew", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_public_endpoint_ignores_a_malformed_token()
    {
        var response = await _scenario.Client("not-a-jwt").GetAsync("HotelOffer");

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    [Fact]
    public async Task A_token_signed_with_another_key_is_rejected()
    {
        var forged = ForgedToken(Guid.NewGuid(), "Forged", "AdminApp");

        var response = await _scenario.Client(forged).GetAsync("UserApp");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // a well formed token with any role, signed with a key that is not the one of the API
    private static string ForgedToken(Guid id, string name, string role)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(new string('x', 64)));
        var token = new JwtSecurityToken("Travel-Agency-Tests", "Travel-Agency-Tests",
            [new Claim("id", id.ToString()), new Claim("name", name), new Claim("role", role)],
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha512Signature));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
