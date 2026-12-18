using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// The admin of an agency manages its managers and employees (/UserAgency): activates and deactivates
// them, edits their name, email and role and sets their passwords. Only the users of its own agency,
// never itself; a new email, role or password ends the sessions of the user.
[Collection(nameof(ApiCollection))]
public class AgencyUserTests
{
    private readonly Scenario _scenario;

    public AgencyUserTests(ApiFactory factory)
    {
        _scenario = new Scenario(factory);
    }

    private static string Email() => $"{Scenario.Unique("user")}@tests.com";

    // a user of the agency with a known email, logged in
    private async Task<(Session session, string email)> User(Session admin, string role = Roles.EmployeeAgency)
    {
        var email = Email();
        (await _scenario.Client(admin).PostAsJsonAsync("UserAgency", new RegisterUserAgencyRequest
        {
            Email = email, Password = "password", Name = "User", Role = role
        })).EnsureSuccessStatusCode();
        return (await _scenario.Login(email, "password"), email);
    }

    private Task<HttpResponseMessage> Edit(Session editor, Guid id, UserAgencyRequest request) =>
        _scenario.Client(editor).PutAsJsonAsync($"UserAgency/{id}", request);

    private Task<HttpResponseMessage> Login(string email, string password = "password") =>
        _scenario.Client().PostAsJsonAsync("auth/login", new LoginRequest { Email = email, Password = password });

    [Fact]
    public async Task The_admin_deactivates_a_user_of_its_agency_and_activates_it_again()
    {
        var admin = await _scenario.Agency();
        var (user, email) = await User(admin);

        var deactivate = await _scenario.SetActive(admin, "UserAgency", user.Id, false);
        var login = await Login(email);
        var listed = await Scenario.Value(await _scenario.Client(admin)
            .GetAsync($"UserAgency/{user.Id}?$select=id,isActive"));

        Assert.Equal(HttpStatusCode.NoContent, deactivate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.False(listed.GetProperty("isActive").GetBoolean());

        Assert.Equal(HttpStatusCode.NoContent, (await _scenario.SetActive(admin, "UserAgency", user.Id, true)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(email)).StatusCode);
    }

    [Fact]
    public async Task The_admin_cannot_switch_itself()
    {
        var admin = await _scenario.Agency();

        var response = await _scenario.SetActive(admin, "UserAgency", admin.Id, false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_admin_edits_a_user_and_a_new_role_ends_its_sessions()
    {
        var admin = await _scenario.Agency();
        var (user, _) = await User(admin);
        var newEmail = Email();

        var response = await Edit(admin, user.Id,
            new UserAgencyRequest { Name = "New name", Email = newEmail, Role = Roles.ManagerAgency });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var listed = await Scenario.Value(await _scenario.Client(admin)
            .GetAsync($"UserAgency/{user.Id}?$select=id,name,email,role"));
        Assert.Equal("New name", listed.GetProperty("name").GetString());
        Assert.Equal(newEmail, listed.GetProperty("email").GetString());
        Assert.Equal(Roles.ManagerAgency, listed.GetProperty("role").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await _scenario.Client(user).GetAsync("ReserveTicket")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(newEmail)).StatusCode);
    }

    [Fact]
    public async Task Changing_only_the_name_keeps_the_sessions()
    {
        var admin = await _scenario.Agency();
        var (user, email) = await User(admin);

        (await Edit(admin, user.Id, new UserAgencyRequest { Name = "Other", Email = email, Role = Roles.EmployeeAgency }))
            .EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.OK, (await _scenario.Client(user).GetAsync("ReserveTicket")).StatusCode);
    }

    [Fact]
    public async Task The_email_of_another_user_is_refused()
    {
        var admin = await _scenario.Agency();
        var (user, _) = await User(admin);
        var (_, taken) = await User(admin);

        var response = await Edit(admin, user.Id,
            new UserAgencyRequest { Name = "User", Email = taken, Role = Roles.EmployeeAgency });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task The_admin_sets_the_password_of_a_user_and_its_sessions_end()
    {
        var admin = await _scenario.Agency();
        var (user, email) = await User(admin);

        var response = await _scenario.Client(admin).PostAsJsonAsync($"UserAgency/{user.Id}/password",
            new AdminPasswordRequest { Password = "new-password" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _scenario.Client(user).GetAsync("ReserveTicket")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Login(email)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(email, "new-password")).StatusCode);
    }

    [Fact]
    public async Task The_users_of_another_agency_are_not_touched()
    {
        var admin = await _scenario.Agency();
        var other = await _scenario.Agency();
        var (user, email) = await User(other);

        var activation = await _scenario.SetActive(admin, "UserAgency", user.Id, false);
        var edit = await Edit(admin, user.Id,
            new UserAgencyRequest { Name = "User", Email = email, Role = Roles.ManagerAgency });
        var password = await _scenario.Client(admin).PostAsJsonAsync($"UserAgency/{user.Id}/password",
            new AdminPasswordRequest { Password = "new-password" });

        Assert.Equal(HttpStatusCode.Forbidden, activation.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, edit.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, password.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(email)).StatusCode);
    }

    [Fact]
    public async Task A_manager_cannot_manage_the_users_of_its_agency()
    {
        var admin = await _scenario.Agency();
        var (manager, _) = await User(admin, Roles.ManagerAgency);
        var (user, _) = await User(admin);

        var response = await _scenario.SetActive(manager, "UserAgency", user.Id, false);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Editing_validates_the_name_the_email_the_role_and_the_password()
    {
        var admin = await _scenario.Agency();
        var (user, _) = await User(admin);

        var edit = await Edit(admin, user.Id, new UserAgencyRequest { Name = "", Email = "not-an-email", Role = Roles.AdminAgency });
        var password = await _scenario.Client(admin).PostAsJsonAsync($"UserAgency/{user.Id}/password",
            new AdminPasswordRequest { Password = "123" });

        Assert.Equal(HttpStatusCode.BadRequest, edit.StatusCode);
        var errors = (await Scenario.Value(edit)).GetProperty("errors");
        Assert.True(errors.TryGetProperty("name", out _));
        Assert.True(errors.TryGetProperty("email", out _));
        Assert.True(errors.TryGetProperty("role", out _));
        Assert.Equal(HttpStatusCode.BadRequest, password.StatusCode);
    }
}
