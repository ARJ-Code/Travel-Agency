using System.Net;
using System.Net.Http.Json;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

[Collection(nameof(ApiCollection))]
public class ValidationTests
{
    private readonly Scenario _scenario;

    public ValidationTests(ApiFactory factory)
    {
        _scenario = new Scenario(factory);
    }

    [Fact]
    public async Task An_invalid_request_answers_400_with_every_error_by_field()
    {
        var response = await _scenario.Client().PostAsJsonAsync("auth/register/tourist", new RegisterTouristRequest
        {
            Email = "not-an-email", Password = "123", Name = "",
            UserIdentity = new UserIdentityRequest { Name = "Person", IdentityDocument = "", Nationality = "Cuba" }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await Scenario.Value(response);
        var errors = problem.GetProperty("errors");
        Assert.True(errors.TryGetProperty("email", out _));
        Assert.True(errors.TryGetProperty("password", out _));
        Assert.True(errors.TryGetProperty("name", out _));
        Assert.True(errors.TryGetProperty("userIdentity.identityDocument", out _));
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("detail").GetString()));
    }

    [Fact]
    public async Task An_offer_that_ends_before_it_starts_is_rejected()
    {
        var agency = await _scenario.Agency();

        var response = await _scenario.Client(agency).PostAsJsonAsync("HotelOffer", new HotelOfferRequest
        {
            Name = Scenario.Unique("offer"), Availability = 1, Description = "Description", Price = 10,
            StartDate = Scenario.InDays(10), EndDate = Scenario.InDays(5), ImageId = await _scenario.Image(),
            Facilities = [], HotelId = await _scenario.Hotel()
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Scenario.Value(response)).GetProperty("errors").TryGetProperty("endDate", out _));
    }

    [Fact]
    public async Task Editing_a_user_validates_the_email_the_role_and_the_password()
    {
        var tourist = await _scenario.Tourist();
        var admin = await _scenario.AppAdmin();

        var edit = await _scenario.Client(admin).PutAsJsonAsync($"AdminUser/{tourist.Id}", new AdminUserRequest
        {
            Name = "", Email = "not-an-email", Role = "AdminApp"
        });
        var password = await _scenario.Client(admin).PostAsJsonAsync($"AdminUser/{tourist.Id}/password",
            new AdminPasswordRequest { Password = "123" });

        Assert.Equal(HttpStatusCode.BadRequest, edit.StatusCode);
        var errors = (await Scenario.Value(edit)).GetProperty("errors");
        Assert.True(errors.TryGetProperty("name", out _));
        Assert.True(errors.TryGetProperty("email", out _));
        Assert.True(errors.TryGetProperty("role", out _));
        Assert.Equal(HttpStatusCode.BadRequest, password.StatusCode);
        Assert.True((await Scenario.Value(password)).GetProperty("errors").TryGetProperty("password", out _));
    }

    [Fact]
    public async Task The_profile_of_a_tourist_needs_a_valid_email_and_identity()
    {
        var tourist = await _scenario.Tourist();

        var response = await _scenario.Client(tourist).PutAsJsonAsync("Tourist/me", new TouristProfileRequest
        {
            Name = "Tourist", Email = "not-an-email",
            UserIdentity = new UserIdentityRequest { Name = "Person", IdentityDocument = "", Nationality = "Cuba" }
        });
        var traveler = await _scenario.Client(tourist).PostAsJsonAsync("Traveler", new UserIdentityRequest
        {
            Name = "", IdentityDocument = "document", Nationality = "Cuba"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await Scenario.Value(response)).GetProperty("errors");
        Assert.True(errors.TryGetProperty("email", out _));
        Assert.True(errors.TryGetProperty("userIdentity.identityDocument", out _));
        Assert.Equal(HttpStatusCode.BadRequest, traveler.StatusCode);
        Assert.True((await Scenario.Value(traveler)).GetProperty("errors").TryGetProperty("name", out _));
    }

    [Fact]
    public async Task A_credit_card_must_be_digits()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var tourist = await _scenario.Tourist();

        var response = await _scenario.Client(tourist).PostAsJsonAsync("ReserveTourist", new ReserveTouristRequest
        {
            Id = offer, IsSingleOffer = true, CreditCard = "not-a-card", UserIdentity = Scenario.Identity(),
            UserIdentities = [Scenario.Identity()]
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Scenario.Value(response)).GetProperty("errors").TryGetProperty("creditCard", out _));
    }

    [Fact]
    public async Task A_valid_request_reaches_the_service()
    {
        var response = await _scenario.Client().PostAsJsonAsync("auth/register/tourist", new RegisterTouristRequest
        {
            Email = $"{Scenario.Unique("tourist")}@tests.com", Password = "password", Name = "Tourist",
            UserIdentity = Scenario.Identity()
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
