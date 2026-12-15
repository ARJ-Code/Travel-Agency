using System.Net;
using System.Net.Http.Json;
using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// The users of the app activate and deactivate users and agencies (/AdminUser, /AdminAgency): an
// inactive user cannot log in nor use the tokens they already have, and an inactive agency blocks all
// its users and stops selling.
[Collection(nameof(ApiCollection))]
public class AccountActivationTests
{
    private readonly Scenario _scenario;

    public AccountActivationTests(ApiFactory factory)
    {
        _scenario = new Scenario(factory);
    }

    private async Task<(Session session, string email)> TouristWithEmail()
    {
        var email = $"{Scenario.Unique("tourist")}@tests.com";
        var response = await _scenario.Client().PostAsJsonAsync("auth/register/tourist", new RegisterTouristRequest
        {
            Email = email, Password = "password", Name = "Tourist", UserIdentity = Scenario.Identity()
        });
        var value = await Scenario.Value(response);
        return (new Session(value.GetProperty("id").GetGuid(), value.GetProperty("token").GetString()!), email);
    }

    private static async Task<string?> Detail(HttpResponseMessage response) =>
        (await Scenario.Value(response)).GetProperty("detail").GetString();

    private Task<HttpResponseMessage> Login(string email, string password = "password") =>
        _scenario.Client().PostAsJsonAsync("auth/login", new LoginRequest { Email = email, Password = password });

    [Fact]
    public async Task An_inactive_user_cannot_log_in()
    {
        var (tourist, email) = await TouristWithEmail();

        var deactivate = await _scenario.SetActive(await _scenario.AppEmployee(), "AdminUser", tourist.Id, false);
        var login = await Login(email);
        var wrong = await Login(email, "wrong-password");

        Assert.Equal(HttpStatusCode.NoContent, deactivate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Equal("The account is disabled", await Detail(login));
        // a wrong password gets the usual answer: the state is only told to who knows the password
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
    }

    [Fact]
    public async Task The_tokens_of_an_inactive_user_stop_working_until_it_is_activated()
    {
        var tourist = await _scenario.Tourist();
        var client = _scenario.Client(tourist);
        var admin = await _scenario.AppAdmin();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("ReserveTourist")).StatusCode);

        (await _scenario.SetActive(admin, "AdminUser", tourist.Id, false)).EnsureSuccessStatusCode();
        var inactive = await client.GetAsync("ReserveTourist");
        var renew = await client.PostAsync("auth/renew", null);
        (await _scenario.SetActive(admin, "AdminUser", tourist.Id, true)).EnsureSuccessStatusCode();
        var active = await client.GetAsync("ReserveTourist");

        Assert.Equal(HttpStatusCode.Unauthorized, inactive.StatusCode);
        Assert.Equal("The account is disabled", await Detail(inactive));
        Assert.Equal(HttpStatusCode.Unauthorized, renew.StatusCode);
        Assert.Equal(HttpStatusCode.OK, active.StatusCode);
    }

    [Fact]
    public async Task An_inactive_agency_blocks_all_its_users_at_once()
    {
        var agency = await _scenario.Agency();
        var email = $"{Scenario.Unique("user")}@tests.com";
        (await _scenario.Client(agency).PostAsJsonAsync("UserAgency", new RegisterUserAgencyRequest
        {
            Email = email, Password = "password", Name = "User", Role = Roles.EmployeeAgency
        })).EnsureSuccessStatusCode();
        var employee = await _scenario.Login(email, "password");
        var app = await _scenario.AppEmployee();
        Assert.Equal(HttpStatusCode.OK, (await _scenario.Client(employee).GetAsync("ReserveTicket")).StatusCode);

        (await _scenario.SetActive(app, "AdminAgency", agency.AgencyId!.Value, false)).EnsureSuccessStatusCode();
        var adminRequest = await _scenario.Client(agency).GetAsync("UserAgency");
        var employeeRequest = await _scenario.Client(employee).GetAsync("ReserveTicket");
        var login = await Login(email);
        (await _scenario.SetActive(app, "AdminAgency", agency.AgencyId!.Value, true)).EnsureSuccessStatusCode();
        var again = await _scenario.Client(employee).GetAsync("ReserveTicket");

        Assert.Equal(HttpStatusCode.Unauthorized, adminRequest.StatusCode);
        Assert.Equal("The agency is disabled", await Detail(adminRequest));
        Assert.Equal(HttpStatusCode.Unauthorized, employeeRequest.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Equal("The agency is disabled", await Detail(login));
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    [Fact]
    public async Task The_offers_of_an_inactive_agency_are_hidden_and_cannot_be_reserved()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);
        var app = await _scenario.AppEmployee();

        (await _scenario.SetActive(app, "AdminAgency", agency.AgencyId!.Value, false)).EnsureSuccessStatusCode();
        var read = await _scenario.Client().GetAsync($"HotelOffer/{offer}");
        var reserve = await _scenario.ReserveOffer(await _scenario.Tourist(), offer);
        (await _scenario.SetActive(app, "AdminAgency", agency.AgencyId!.Value, true)).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, reserve.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _scenario.Client().GetAsync($"HotelOffer/{offer}")).StatusCode);
        Assert.True((await _scenario.ReserveOffer(await _scenario.Tourist(), offer)).IsSuccessStatusCode);
    }

    [Fact]
    public async Task The_users_of_the_app_list_every_user()
    {
        var (tourist, email) = await TouristWithEmail();
        var agency = await _scenario.Agency();
        var client = _scenario.Client(await _scenario.AppEmployee());

        var tourists = await client.GetAsync($"AdminUser?$filter=email eq '{email}'");
        var agencyUsers = await client.GetAsync($"AdminUser?$filter=agencyId eq {agency.AgencyId}");
        var page = await client.GetAsync("AdminUser?$filter=role eq 'Tourist' and isActive eq true&$top=1&$count=true");

        var found = Assert.Single((await Scenario.Value(tourists)).EnumerateArray());
        Assert.Equal(tourist.Id, found.GetProperty("id").GetGuid());
        Assert.Equal(Roles.Tourist, found.GetProperty("role").GetString());
        Assert.True(found.GetProperty("isActive").GetBoolean());
        Assert.True(found.GetProperty("createdAt").GetDateTimeOffset() > DateTimeOffset.UtcNow.AddMinutes(-5));
        Assert.DoesNotContain("password", await tourists.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        var admin = Assert.Single((await Scenario.Value(agencyUsers)).EnumerateArray());
        Assert.Equal(agency.Id, admin.GetProperty("id").GetGuid());
        Assert.Equal(Roles.AdminAgency, admin.GetProperty("role").GetString());
        Assert.False(string.IsNullOrEmpty(admin.GetProperty("agencyName").GetString()));

        Assert.Single((await Scenario.Value(page)).EnumerateArray());
        Assert.True(long.Parse(page.Headers.GetValues("X-Total-Count").Single()) >= 1);
    }

    [Fact]
    public async Task The_users_of_the_app_list_every_agency()
    {
        var agency = await _scenario.Agency();
        await _scenario.AgencyUser(agency, Roles.ManagerAgency);
        await _scenario.HotelOffer(agency);

        var response = await _scenario.Client(await _scenario.AppAdmin())
            .GetAsync($"AdminAgency/{agency.AgencyId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var value = await Scenario.Value(response);
        Assert.Equal(2, value.GetProperty("userCount").GetInt32());
        Assert.Equal(1, value.GetProperty("offerCount").GetInt32());
        Assert.True(value.GetProperty("isActive").GetBoolean());
    }

    [Theory]
    [InlineData("AdminUser")]
    [InlineData("AdminAgency")]
    public async Task Agency_users_and_tourists_cannot_manage_accounts(string resource)
    {
        var agency = await _scenario.Agency();
        var tourist = await _scenario.Tourist();
        var target = resource == "AdminUser" ? tourist.Id : agency.AgencyId!.Value;

        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.Client(agency).GetAsync(resource)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.Client(tourist).GetAsync(resource)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.SetActive(agency, resource, target, false)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.SetActive(tourist, resource, target, false)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _scenario.Client().GetAsync(resource)).StatusCode);
    }

    [Fact]
    public async Task Only_the_admin_of_the_app_deactivates_its_users()
    {
        var employee = await _scenario.AppEmployee();
        var other = await _scenario.AppEmployee();

        var byEmployee = await _scenario.SetActive(employee, "AdminUser", other.Id, false);
        var byAdmin = await _scenario.SetActive(await _scenario.AppAdmin(), "AdminUser", other.Id, false);

        Assert.Equal(HttpStatusCode.Forbidden, byEmployee.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, byAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _scenario.Client(other).GetAsync("AdminUser")).StatusCode);
    }

    [Fact]
    public async Task Nobody_deactivates_themselves()
    {
        var employee = await _scenario.AppEmployee();

        var response = await _scenario.SetActive(employee, "AdminUser", employee.Id, false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _scenario.Client(employee).GetAsync("AdminUser")).StatusCode);
    }

    [Fact]
    public async Task Activating_users_and_agencies_is_audited()
    {
        var agency = await _scenario.Agency();
        var employee = await _scenario.AgencyUser(agency, Roles.EmployeeAgency);
        var app = await _scenario.AppEmployee();

        (await _scenario.SetActive(app, "AdminUser", employee.Id, false)).EnsureSuccessStatusCode();
        (await _scenario.SetActive(app, "AdminAgency", agency.AgencyId!.Value, false)).EnsureSuccessStatusCode();
        (await _scenario.SetActive(app, "AdminAgency", agency.AgencyId!.Value, true)).EnsureSuccessStatusCode();

        var response = await _scenario.Client(agency)
            .GetAsync($"AdminAudit?$filter=agencyId eq {agency.AgencyId} and action ne 'AgencyApproved'&$orderby=createdAt");
        var actions = (await Scenario.Value(response)).EnumerateArray()
            .Select(e => e.GetProperty("action").GetString());
        Assert.Equal(["UserDeactivated", "AgencyDeactivated", "AgencyActivated"], actions);
    }
}
