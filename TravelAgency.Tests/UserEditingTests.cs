using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// The users of the app edit users (PUT /AdminUser/{id}) and set their passwords: the admin of the app
// any user, an employee of the app only tourists and agency users. A new email, role or password ends
// the sessions of the user.
[Collection(nameof(ApiCollection))]
public class UserEditingTests
{
    private readonly Scenario _scenario;

    public UserEditingTests(ApiFactory factory)
    {
        _scenario = new Scenario(factory);
    }

    private static string Email() => $"{Scenario.Unique("user")}@tests.com";

    private static async Task<string?> Detail(HttpResponseMessage response) =>
        (await Scenario.Value(response)).GetProperty("detail").GetString();

    private async Task<(Session session, string email)> Tourist(UserIdentityRequest? identity = null)
    {
        var email = Email();
        var response = await _scenario.Client().PostAsJsonAsync("auth/register/tourist", new RegisterTouristRequest
        {
            Email = email, Password = "password", Name = "Tourist", UserIdentity = identity ?? Scenario.Identity()
        });
        var value = await Scenario.Value(response);
        return (new Session(value.GetProperty("id").GetGuid(), value.GetProperty("token").GetString()!), email);
    }

    private async Task<(Session session, string email)> AppEmployee()
    {
        var email = Email();
        (await _scenario.Client(await _scenario.AppAdmin()).PostAsJsonAsync("UserApp", new RegisterUserAppRequest
        {
            Email = email, Password = "password", Name = "Employee"
        })).EnsureSuccessStatusCode();
        return (await _scenario.Login(email, "password"), email);
    }

    private Task<HttpResponseMessage> Edit(Session editor, Guid id, AdminUserRequest request) =>
        _scenario.Client(editor).PutAsJsonAsync($"AdminUser/{id}", request);

    private Task<HttpResponseMessage> Login(string email, string password = "password") =>
        _scenario.Client().PostAsJsonAsync("auth/login", new LoginRequest { Email = email, Password = password });

    [Fact]
    public async Task An_employee_of_the_app_edits_a_tourist()
    {
        var (tourist, email) = await Tourist();
        var (employee, _) = await AppEmployee();
        var newEmail = Email();

        var response = await Edit(employee, tourist.Id, new AdminUserRequest { Name = "New name", Email = newEmail });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var value = await Scenario.Value(response);
        Assert.Equal("New name", value.GetProperty("name").GetString());
        Assert.Equal(newEmail, value.GetProperty("email").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await Login(email)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(newEmail)).StatusCode);
    }

    [Fact]
    public async Task A_new_email_ends_the_sessions_of_the_user()
    {
        var (tourist, _) = await Tourist();
        var client = _scenario.Client(tourist);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("ReserveTourist")).StatusCode);

        (await Edit(await _scenario.AppAdmin(), tourist.Id, new AdminUserRequest { Name = "Tourist", Email = Email() }))
            .EnsureSuccessStatusCode();
        var response = await client.GetAsync("ReserveTourist");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("The session ended, log in again", await Detail(response));
    }

    [Fact]
    public async Task Changing_only_the_name_keeps_the_sessions()
    {
        var (tourist, email) = await Tourist();

        (await Edit(await _scenario.AppAdmin(), tourist.Id, new AdminUserRequest { Name = "Other", Email = email }))
            .EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.OK, (await _scenario.Client(tourist).GetAsync("ReserveTourist")).StatusCode);
    }

    [Fact]
    public async Task An_employee_of_the_app_changes_the_role_of_an_agency_user()
    {
        var agency = await _scenario.Agency();
        var user = await _scenario.AgencyUser(agency, Roles.EmployeeAgency);
        var (employee, _) = await AppEmployee();
        var email = (await Scenario.Value(await _scenario.Client(employee)
            .GetAsync($"AdminUser/{user.Id}"))).GetProperty("email").GetString()!;

        var response = await Edit(employee, user.Id,
            new AdminUserRequest { Name = "User", Email = email, Role = Roles.ManagerAgency });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var value = await Scenario.Value(response);
        Assert.Equal(Roles.ManagerAgency, value.GetProperty("role").GetString());
        Assert.Equal(agency.AgencyId, value.GetProperty("agencyId").GetGuid());
        // the old token had the old role
        Assert.Equal(HttpStatusCode.Unauthorized, (await _scenario.Client(user).GetAsync("UserAgency")).StatusCode);
    }

    [Fact]
    public async Task The_admin_of_an_agency_and_the_users_of_the_app_keep_their_roles()
    {
        var agency = await _scenario.Agency();
        var (employee, employeeEmail) = await AppEmployee();
        var admin = await _scenario.AppAdmin();
        var agencyEmail = (await Scenario.Value(await _scenario.Client(admin)
            .GetAsync($"AdminUser/{agency.Id}"))).GetProperty("email").GetString()!;

        var agencyAdmin = await Edit(admin, agency.Id,
            new AdminUserRequest { Name = "Admin", Email = agencyEmail, Role = Roles.ManagerAgency });
        var appEmployee = await Edit(admin, employee.Id,
            new AdminUserRequest { Name = "Employee", Email = employeeEmail, Role = Roles.EmployeeAgency });

        Assert.Equal(HttpStatusCode.BadRequest, agencyAdmin.StatusCode);
        Assert.Equal("The role of this user cannot be changed", await Detail(agencyAdmin));
        Assert.Equal(HttpStatusCode.BadRequest, appEmployee.StatusCode);
    }

    [Fact]
    public async Task The_admin_of_the_app_edits_an_employee_of_the_app()
    {
        var (employee, _) = await AppEmployee();

        var response = await Edit(await _scenario.AppAdmin(), employee.Id,
            new AdminUserRequest { Name = "Renamed", Email = Email() });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task An_employee_of_the_app_cannot_edit_another_one()
    {
        var (employee, _) = await AppEmployee();
        var (other, email) = await AppEmployee();

        var edit = await Edit(employee, other.Id, new AdminUserRequest { Name = "Renamed", Email = email });
        var password = await _scenario.Client(employee).PostAsJsonAsync($"AdminUser/{other.Id}/password",
            new AdminPasswordRequest { Password = "new-password" });

        Assert.Equal(HttpStatusCode.Forbidden, edit.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, password.StatusCode);
    }

    [Fact]
    public async Task Agency_users_and_tourists_cannot_edit_users()
    {
        var (tourist, email) = await Tourist();
        var agency = await _scenario.Agency();
        var request = new AdminUserRequest { Name = "Renamed", Email = email };

        Assert.Equal(HttpStatusCode.Forbidden, (await Edit(agency, tourist.Id, request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Edit(tourist, tourist.Id, request)).StatusCode);
    }

    [Fact]
    public async Task An_email_of_another_user_is_a_conflict()
    {
        var (tourist, _) = await Tourist();
        var (_, other) = await Tourist();

        var response = await Edit(await _scenario.AppAdmin(), tourist.Id,
            new AdminUserRequest { Name = "Tourist", Email = other });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Only_tourists_have_an_identity()
    {
        var agency = await _scenario.Agency();
        var admin = await _scenario.AppAdmin();
        var email = (await Scenario.Value(await _scenario.Client(admin)
            .GetAsync($"AdminUser/{agency.Id}"))).GetProperty("email").GetString()!;

        var response = await Edit(admin, agency.Id,
            new AdminUserRequest { Name = "Admin", Email = email, UserIdentity = Scenario.Identity() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_identity_of_a_tourist_is_replaced_unless_another_tourist_has_it()
    {
        var (tourist, email) = await Tourist();
        var taken = Scenario.Identity();
        await Tourist(taken);
        var admin = await _scenario.AppAdmin();
        var identity = Scenario.Identity();

        var changed = await Edit(admin, tourist.Id,
            new AdminUserRequest { Name = "Tourist", Email = email, UserIdentity = identity });
        var conflict = await Edit(admin, tourist.Id,
            new AdminUserRequest { Name = "Tourist", Email = email, UserIdentity = taken });
        var login = await Scenario.Value(await Login(email));

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal(identity.IdentityDocument,
            login.GetProperty("userIdentity").GetProperty("identityDocument").GetString());
    }

    [Fact]
    public async Task The_name_of_the_identity_of_a_tourist_is_corrected()
    {
        var identity = Scenario.Identity();
        var (tourist, email) = await Tourist(identity);
        identity.Name = Scenario.Unique("corrected");

        var response = await Edit(await _scenario.AppAdmin(), tourist.Id,
            new AdminUserRequest { Name = "Tourist", Email = email, UserIdentity = identity });
        var login = await Scenario.Value(await Login(email));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(identity.Name, (await Scenario.Value(response)).GetProperty("identityName").GetString());
        Assert.Equal(identity.Name, login.GetProperty("userIdentity").GetProperty("name").GetString());
    }

    [Fact]
    public async Task A_tourist_cannot_take_the_document_of_a_person_with_another_name()
    {
        // a person who reserved, but is not a tourist
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);
        var person = Scenario.Identity();
        (await _scenario.Client(agency).PostAsJsonAsync("ReserveTicket", new ReserveTicketRequest
        {
            Id = offer, IsSingleOffer = true, UserIdentity = person, UserIdentities = [person]
        })).EnsureSuccessStatusCode();
        var (tourist, email) = await Tourist();

        var other = await Edit(await _scenario.AppAdmin(), tourist.Id, new AdminUserRequest
        {
            Name = "Tourist", Email = email, UserIdentity = new UserIdentityRequest
            {
                Name = "Another name", IdentityDocument = person.IdentityDocument, NationalityCode = person.NationalityCode
            }
        });
        var same = await Edit(await _scenario.AppAdmin(), tourist.Id,
            new AdminUserRequest { Name = "Tourist", Email = email, UserIdentity = person });

        Assert.Equal(HttpStatusCode.Conflict, other.StatusCode);
        Assert.Equal(HttpStatusCode.OK, same.StatusCode);
    }

    [Fact]
    public async Task A_new_password_replaces_the_old_one_and_ends_the_sessions()
    {
        var (tourist, email) = await Tourist();
        var (employee, _) = await AppEmployee();

        var response = await _scenario.Client(employee).PostAsJsonAsync($"AdminUser/{tourist.Id}/password",
            new AdminPasswordRequest { Password = "new-password" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Login(email)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(email, "new-password")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _scenario.Client(tourist).GetAsync("ReserveTourist")).StatusCode);
    }

    [Fact]
    public async Task Editing_a_user_records_the_changes_without_passwords()
    {
        var (tourist, email) = await Tourist();
        var (employee, _) = await AppEmployee();

        (await Edit(employee, tourist.Id, new AdminUserRequest { Name = "Renamed", Email = email }))
            .EnsureSuccessStatusCode();
        (await _scenario.Client(employee).PostAsJsonAsync($"AdminUser/{tourist.Id}/password",
            new AdminPasswordRequest { Password = "new-password" })).EnsureSuccessStatusCode();

        var entries = (await Scenario.Value(await _scenario.Client(await _scenario.AppAdmin())
            .GetAsync($"AdminAudit?$filter=targetId eq {tourist.Id}&$orderby=createdAt"))).EnumerateArray().ToArray();
        Assert.Equal(["UserEdited", "UserPasswordSet"], entries.Select(e => e.GetProperty("action").GetString()));
        var data = JsonDocument.Parse(entries[0].GetProperty("data").GetString()!).RootElement;
        Assert.Equal("Tourist", data.GetProperty("before").GetProperty("name").GetString());
        Assert.Equal("Renamed", data.GetProperty("after").GetProperty("name").GetString());
        Assert.False(data.GetProperty("after").TryGetProperty("email", out _));
        Assert.Equal(JsonValueKind.Null, entries[1].GetProperty("data").ValueKind);
    }
}
