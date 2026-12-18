using Microsoft.Extensions.DependencyInjection;
using TravelAgency.Logic.Auth;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// Edge cases of login, users of the agencies and passwords.
[Collection(nameof(ApiCollection))]
public class AccountTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public AccountTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    [Fact]
    public async Task An_unknown_email_and_a_wrong_password_get_the_same_answer()
    {
        var email = $"{Scenario.Unique("tourist")}@tests.com";
        await _scenario.Client().PostAsJsonAsync("auth/register/tourist", new RegisterTouristRequest
        {
            Email = email, Password = "password", Name = "Tourist", UserIdentity = Scenario.Identity()
        });

        var unknown = await _scenario.Client().PostAsJsonAsync("auth/login",
            new LoginRequest { Email = $"{Scenario.Unique("nobody")}@tests.com", Password = "password" });
        var wrong = await _scenario.Client().PostAsJsonAsync("auth/login",
            new LoginRequest { Email = email, Password = "wrong-password" });

        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal(unknown.StatusCode, wrong.StatusCode);
        Assert.Equal((await Scenario.Value(unknown)).GetProperty("detail").GetString(),
            (await Scenario.Value(wrong)).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task The_admin_of_the_app_keeps_their_id()
    {
        var first = await _scenario.Login(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var second = await _scenario.Login(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        var renew = await _scenario.Client(first).PostAsync("auth/renew", null);

        Assert.Equal(first.Id, second.Id);
        Assert.Equal(first.Id, (await Scenario.Value(renew)).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task A_new_password_must_be_long_enough()
    {
        var tourist = await _scenario.Tourist();

        var response = await _scenario.Client(tourist).PostAsJsonAsync("auth/changePassword",
            new ChangePasswordRequest { OldPassword = "password", NewPassword = "123" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_token_of_a_removed_admin_stops_working()
    {
        var admin = await _scenario.Agency();
        await _factory.WithContext(async context =>
        {
            await context.UserAgencies.Where(u => u.Id == admin.Id).ExecuteDeleteAsync();
        });
        // the login cached the state of the user for a minute; a deletion through the API would forget it
        using (var scope = _factory.Services.CreateScope())
            scope.ServiceProvider.GetRequiredService<AccountStatus>().ForgetUser(admin.Id);

        // the token has not expired, but its user no longer exists
        var response = await _scenario.Client(admin).PostAsJsonAsync("UserAgency", new RegisterUserAgencyRequest
        {
            Email = $"{Scenario.Unique("user")}@tests.com", Password = "password", Name = "User",
            Role = Roles.EmployeeAgency
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
