using System.Net;
using System.Net.Http.Json;
using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// The profile of an agency: the agency edits its contact data (GET/PUT /Agency/me), the admin of the app
// every field (PUT /AdminAgency/{id}), and anyone reads the public profile of an approved agency.
[Collection(nameof(ApiCollection))]
public class AgencyProfileTests
{
    private readonly Scenario _scenario;

    public AgencyProfileTests(ApiFactory factory)
    {
        _scenario = new Scenario(factory);
    }

    private static AgencyContactRequest Contact(Guid? logoId = null) => new()
    {
        Address = "New address", Phone = "+1 (305) 555-0100", ContactEmail = $"{Scenario.Unique("contact")}@tests.com",
        Website = "https://new.tests.com", Description = "New description", FaxNumber = 42, LogoId = logoId
    };

    private AdminAgencyRequest Full(string? name = null) => new()
    {
        Name = name ?? Scenario.Unique("agency"), LegalName = "New Legal S.L.", TaxId = "B-12345678",
        CountryCode = "ES", Address = "Gran Via 1", Phone = "+34 600 000 000", ContactEmail = "new@tests.com"
    };

    [Fact]
    public async Task Every_user_of_the_agency_reads_its_profile()
    {
        var admin = await _scenario.Agency();
        var employee = await _scenario.AgencyUser(admin, Roles.EmployeeAgency);

        var response = await _scenario.Client(employee).GetAsync("Agency/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var value = await Scenario.Value(response);
        Assert.Equal(admin.AgencyId, value.GetProperty("id").GetGuid());
        Assert.Equal(AgencyStatus.Approved, value.GetProperty("status").GetString());
        Assert.Equal("Agency S.A.", value.GetProperty("legalName").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.Client(await _scenario.Tourist()).GetAsync("Agency/me")).StatusCode);
    }

    [Theory]
    [InlineData(Roles.AdminAgency)]
    [InlineData(Roles.ManagerAgency)]
    public async Task The_admin_and_managers_edit_the_contact_data(string role)
    {
        var admin = await _scenario.Agency();
        var editor = role == Roles.AdminAgency ? admin : await _scenario.AgencyUser(admin, role);
        var logo = await _scenario.Image();
        var request = Contact(logo);

        var response = await _scenario.Client(editor).PutAsJsonAsync("Agency/me", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var value = await Scenario.Value(response);
        Assert.Equal("New address", value.GetProperty("address").GetString());
        Assert.Equal(request.ContactEmail, value.GetProperty("contactEmail").GetString());
        Assert.Equal(42, value.GetProperty("faxNumber").GetInt64());
        Assert.Equal(logo, value.GetProperty("logoId").GetGuid());
        Assert.StartsWith("https://images.tests.com/", value.GetProperty("logoUrl").GetString());
        var audit = await Scenario.Value(await _scenario.Client(admin)
            .GetAsync($"AdminAudit?$filter=targetId eq {admin.AgencyId} and action eq 'AgencyEdited'"));
        Assert.Equal(1, audit.GetArrayLength());
        Assert.Contains("New address", audit[0].GetProperty("data").GetString());
    }

    [Fact]
    public async Task An_employee_of_the_agency_cannot_edit_it()
    {
        var admin = await _scenario.Agency();
        var employee = await _scenario.AgencyUser(admin, Roles.EmployeeAgency);

        var response = await _scenario.Client(employee).PutAsJsonAsync("Agency/me", Contact());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task The_agency_cannot_change_the_reviewed_data()
    {
        var admin = await _scenario.Agency();
        var client = _scenario.Client(admin);
        var before = await Scenario.Value(await client.GetAsync("Agency/me"));

        // the fields of the admin request are not in the agency's: they are ignored
        var response = await client.PutAsJsonAsync("Agency/me", new AdminAgencyRequest
        {
            Name = Scenario.Unique("renamed"), LegalName = "Other", TaxId = "Other", CountryCode = "PA",
            Address = "Address", Phone = "+53 5 555 5555", ContactEmail = "contact@tests.com"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var after = await Scenario.Value(response);
        foreach (var field in new[] { "name", "legalName", "taxId", "countryCode", "status" })
            Assert.Equal(before.GetProperty(field).GetString(), after.GetProperty(field).GetString());
    }

    [Fact]
    public async Task The_contact_data_is_validated()
    {
        var admin = await _scenario.Agency();
        var request = Contact();
        request.ContactEmail = "not-an-email";
        request.Website = "agency.com";

        var response = await _scenario.Client(admin).PutAsJsonAsync("Agency/me", request);
        var unknownLogo = await _scenario.Client(admin).PutAsJsonAsync("Agency/me", Contact(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownLogo.StatusCode);
    }

    [Fact]
    public async Task The_admin_of_the_app_edits_every_field()
    {
        var agency = await _scenario.Agency();
        var request = Full();

        var response = await _scenario.Client(await _scenario.AppAdmin()).PutAsJsonAsync($"AdminAgency/{agency.AgencyId}", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var value = await Scenario.Value(response);
        Assert.Equal(request.Name, value.GetProperty("name").GetString());
        Assert.Equal("B-12345678", value.GetProperty("taxId").GetString());
        Assert.Equal("ES", value.GetProperty("countryCode").GetString());
        var audit = await Scenario.Value(await _scenario.Client(await _scenario.AppAdmin())
            .GetAsync($"AdminAudit?$filter=targetId eq {agency.AgencyId} and action eq 'AgencyEdited'"));
        Assert.Contains("B-12345678", audit[0].GetProperty("data").GetString());
    }

    [Fact]
    public async Task Only_the_admin_of_the_app_edits_an_agency()
    {
        var agency = await _scenario.Agency();
        var url = $"AdminAgency/{agency.AgencyId}";

        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.Client(await _scenario.AppEmployee()).PutAsJsonAsync(url, Full())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.Client(agency).PutAsJsonAsync(url, Full())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.Client(await _scenario.Tourist()).PutAsJsonAsync(url, Full())).StatusCode);
    }

    [Fact]
    public async Task The_name_of_an_agency_stays_unique()
    {
        var agency = await _scenario.Agency();
        var other = await _scenario.Agency();
        var admin = _scenario.Client(await _scenario.AppAdmin());
        var otherName = (await Scenario.Value(await admin.GetAsync($"AdminAgency/{other.AgencyId}"))).GetProperty("name").GetString();

        var response = await admin.PutAsJsonAsync($"AdminAgency/{agency.AgencyId}", Full(otherName));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task The_public_profile_of_an_approved_agency_has_no_private_data()
    {
        var agency = await _scenario.Agency();

        var response = await _scenario.Client().GetAsync($"Agency/{agency.AgencyId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var value = await Scenario.Value(response);
        Assert.Equal("Description", value.GetProperty("description").GetString());
        foreach (var field in new[] { "taxId", "legalName", "status", "registrationFee", "rejectionReason", "documents" })
            Assert.False(value.TryGetProperty(field, out _), field);
    }

    [Fact]
    public async Task Pending_and_inactive_agencies_have_no_public_profile()
    {
        var pending = await _scenario.PendingAgency();
        var inactive = await _scenario.Agency();
        await _scenario.SetActive(await _scenario.AppAdmin(), "AdminAgency", inactive.AgencyId!.Value, false);

        Assert.Equal(HttpStatusCode.NotFound, (await _scenario.Client().GetAsync($"Agency/{pending}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _scenario.Client().GetAsync($"Agency/{inactive.AgencyId}")).StatusCode);
    }
}
