using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// A tourist edits their data (/Tourist/me) and saves the travelers they reserve for (/Traveler), which
// a reserve takes by id.
[Collection(nameof(ApiCollection))]
public class TouristProfileTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public TouristProfileTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    private static string Email() => $"{Scenario.Unique("tourist")}@tests.com";

    private async Task<(Session session, string email, UserIdentityRequest identity)> Tourist()
    {
        var email = Email();
        var identity = Scenario.Identity();
        var response = await _scenario.Client().PostAsJsonAsync("auth/register/tourist", new RegisterTouristRequest
        {
            Email = email, Password = "password", Name = "Tourist", UserIdentity = identity
        });
        var value = await Scenario.Value(response);
        return (new Session(value.GetProperty("id").GetGuid(), value.GetProperty("token").GetString()!), email, identity);
    }

    private Task<HttpResponseMessage> Update(Session tourist, TouristProfileRequest request) =>
        _scenario.Client(tourist).PutAsJsonAsync("Tourist/me", request);

    private async Task<Guid> Traveler(Session tourist, UserIdentityRequest? identity = null)
    {
        var response = await _scenario.Client(tourist).PostAsJsonAsync("Traveler", identity ?? Scenario.Identity());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Scenario.Value(response)).GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task A_tourist_reads_their_profile()
    {
        var (tourist, email, identity) = await Tourist();

        var response = await _scenario.Client(tourist).GetAsync("Tourist/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var value = await Scenario.Value(response);
        Assert.Equal(email, value.GetProperty("email").GetString());
        Assert.Equal(identity.IdentityDocument,
            value.GetProperty("userIdentity").GetProperty("identityDocument").GetString());
        Assert.DoesNotContain("password", await response.Content.ReadAsStringAsync(),
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_tourist_edits_their_name_and_identity_and_keeps_the_session()
    {
        var (tourist, email, _) = await Tourist();
        var identity = Scenario.Identity();

        var response = await Update(tourist,
            new TouristProfileRequest { Name = "New name", Email = email, UserIdentity = identity });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var value = await Scenario.Value(response);
        Assert.Equal("New name", value.GetProperty("name").GetString());
        Assert.Equal(identity.Name, value.GetProperty("userIdentity").GetProperty("name").GetString());
        Assert.False(string.IsNullOrEmpty(value.GetProperty("token").GetString()));
        Assert.Equal(HttpStatusCode.OK, (await _scenario.Client(tourist).GetAsync("Tourist/me")).StatusCode);
    }

    [Fact]
    public async Task A_new_email_needs_the_password_and_ends_the_other_sessions()
    {
        var (tourist, _, identity) = await Tourist();
        var newEmail = Email();

        var withoutPassword = await Update(tourist,
            new TouristProfileRequest { Name = "Tourist", Email = newEmail, UserIdentity = identity });
        var wrongPassword = await Update(tourist, new TouristProfileRequest
        {
            Name = "Tourist", Email = newEmail, UserIdentity = identity, CurrentPassword = "wrong"
        });
        var changed = await Update(tourist, new TouristProfileRequest
        {
            Name = "Tourist", Email = newEmail, UserIdentity = identity, CurrentPassword = "password"
        });

        Assert.Equal(HttpStatusCode.BadRequest, withoutPassword.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var token = (await Scenario.Value(changed)).GetProperty("token").GetString();
        Assert.Equal(HttpStatusCode.Unauthorized, (await _scenario.Client(tourist).GetAsync("Tourist/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _scenario.Client(token).GetAsync("Tourist/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _scenario.Client().PostAsJsonAsync("auth/login",
            new LoginRequest { Email = newEmail, Password = "password" })).StatusCode);
    }

    [Fact]
    public async Task The_email_of_another_user_is_a_conflict()
    {
        var (tourist, _, identity) = await Tourist();
        var (_, other, _) = await Tourist();

        var response = await Update(tourist, new TouristProfileRequest
        {
            Name = "Tourist", Email = other, UserIdentity = identity, CurrentPassword = "password"
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Only_tourists_have_a_profile_and_travelers()
    {
        var agency = await _scenario.Agency();
        var employee = await _scenario.AppEmployee();

        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.Client(agency).GetAsync("Tourist/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.Client(employee).GetAsync("Traveler")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _scenario.Client(agency).PostAsJsonAsync("Traveler", Scenario.Identity())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _scenario.Client().GetAsync("Tourist/me")).StatusCode);
    }

    [Fact]
    public async Task A_tourist_saves_edits_and_deletes_travelers()
    {
        var (tourist, _, _) = await Tourist();
        var client = _scenario.Client(tourist);
        var id = await Traveler(tourist);
        var edited = Scenario.Identity();

        var update = await client.PutAsJsonAsync($"Traveler/{id}", edited);
        var read = await Scenario.Value(await client.GetAsync($"Traveler/{id}"));
        var delete = await client.DeleteAsync($"Traveler/{id}");
        var list = await Scenario.Value(await client.GetAsync("Traveler"));

        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        Assert.Equal(edited.Name, read.GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(0, list.GetArrayLength());
    }

    [Fact]
    public async Task A_traveler_is_saved_once()
    {
        var (tourist, _, _) = await Tourist();
        var identity = Scenario.Identity();
        await Traveler(tourist, identity);

        var again = await _scenario.Client(tourist).PostAsJsonAsync("Traveler", identity);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task The_travelers_of_a_tourist_are_only_theirs()
    {
        var (tourist, _, _) = await Tourist();
        var (other, _, _) = await Tourist();
        var id = await Traveler(tourist);
        var client = _scenario.Client(other);

        var list = await Scenario.Value(await client.GetAsync("Traveler"));
        var read = await client.GetAsync($"Traveler/{id}");
        var update = await client.PutAsJsonAsync($"Traveler/{id}", Scenario.Identity());
        var delete = await client.DeleteAsync($"Traveler/{id}");

        Assert.Equal(0, list.GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Fact]
    public async Task A_reserve_takes_saved_travelers_and_the_tourist_pays_by_default()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var (tourist, _, identity) = await Tourist();
        var saved = Scenario.Identity();
        var id = await Traveler(tourist, saved);
        var person = Scenario.Identity();

        var response = await _scenario.Client(tourist).PostAsJsonAsync("ReserveTourist", new ReserveTouristRequest
        {
            Id = offer, IsSingleOffer = true, CreditCard = "4242424242424242", UserIdentities = [person],
            TravelerIds = [id]
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var reserveId = (await Scenario.Value(response)).GetProperty("id").GetGuid();
        var (people, payer) = await _factory.WithContext(async context =>
        {
            var reserve = await context.ReserveTourists.Include(r => r.UserIdentities)
                .Include(r => r.Payment).ThenInclude(p => p.UserIdentity).SingleAsync(r => r.Id == reserveId);
            return (reserve.UserIdentities.Select(u => u.Name).Order().ToArray(), reserve.Payment.UserIdentity.Name);
        });
        Assert.Equal(new[] { person.Name, saved.Name }.Order().ToArray(), people);
        Assert.Equal(identity.Name, payer);
    }

    [Fact]
    public async Task Editing_a_traveler_does_not_change_the_reserves_already_made()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var (tourist, _, _) = await Tourist();
        var saved = Scenario.Identity();
        var id = await Traveler(tourist, saved);
        var response = await _scenario.Client(tourist).PostAsJsonAsync("ReserveTourist", new ReserveTouristRequest
        {
            Id = offer, IsSingleOffer = true, CreditCard = "4242424242424242", TravelerIds = [id]
        });
        var reserveId = (await Scenario.Value(response)).GetProperty("id").GetGuid();

        (await _scenario.Client(tourist).PutAsJsonAsync($"Traveler/{id}", Scenario.Identity())).EnsureSuccessStatusCode();
        (await _scenario.Client(tourist).DeleteAsync($"Traveler/{id}")).EnsureSuccessStatusCode();

        var people = await _factory.WithContext(context => context.ReserveTourists.Where(r => r.Id == reserveId)
            .SelectMany(r => r.UserIdentities).Select(u => u.IdentityDocument).ToListAsync());
        Assert.Equal([saved.IdentityDocument], people);
    }

    [Fact]
    public async Task A_reserve_cannot_take_the_travelers_of_another_tourist()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var (tourist, _, _) = await Tourist();
        var (other, _, _) = await Tourist();
        var id = await Traveler(other);

        var response = await _scenario.Client(tourist).PostAsJsonAsync("ReserveTourist", new ReserveTouristRequest
        {
            Id = offer, IsSingleOffer = true, CreditCard = "4242424242424242", TravelerIds = [id]
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Traveler not found", (await Scenario.Value(response)).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task A_reserve_without_people_nor_travelers_is_rejected()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var (tourist, _, _) = await Tourist();

        var response = await _scenario.Client(tourist).PostAsJsonAsync("ReserveTourist", new ReserveTouristRequest
        {
            Id = offer, IsSingleOffer = true, CreditCard = "4242424242424242"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Scenario.Value(response)).GetProperty("errors").TryGetProperty("userIdentities", out _));
    }

    [Fact]
    public async Task A_counter_sale_still_needs_who_pays()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);

        var response = await _scenario.Client(agency).PostAsJsonAsync("ReserveTicket", new ReserveTicketRequest
        {
            Id = offer, IsSingleOffer = true, UserIdentities = [Scenario.Identity()]
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Scenario.Value(response)).GetProperty("errors").TryGetProperty("userIdentity", out _));
    }
}
