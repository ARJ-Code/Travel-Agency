using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// A new agency registers with its profile and documents and logs in at once, but while it is pending (or
// rejected) its users only read, edit their account and complete the profile and documents of the agency:
// selling waits until a user of the app approves it. A rejected one is fixed and sent to a new review.
[Collection(nameof(ApiCollection))]
public class AgencyReviewTests
{
    private readonly ApiFactory _factory;

    private readonly Scenario _scenario;

    public AgencyReviewTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    private static async Task<string?> Detail(HttpResponseMessage response) =>
        (await Scenario.Value(response)).GetProperty("detail").GetString();

    private Task<HttpResponseMessage> Login(RegisterAgencyRequest request) =>
        _scenario.Client().PostAsJsonAsync("auth/login",
            new LoginRequest { Email = request.Email, Password = request.Password });

    private async Task<HttpResponseMessage> Reject(Session? session, Guid id, string reason = "Missing license") =>
        await _scenario.Client(session).PostAsJsonAsync($"AdminAgency/{id}/reject", new AgencyRejectRequest { Reason = reason });

    private async Task<HttpResponseMessage> CreateOffer(Session agency) =>
        await _scenario.Client(agency).PostAsJsonAsync("HotelOffer", new HotelOfferRequest
        {
            Name = Scenario.Unique("offer"), Availability = 1, Description = "Description", Price = 10,
            StartDate = Scenario.InDays(10), EndDate = Scenario.InDays(12), ImageId = await _scenario.Image(),
            Facilities = [], HotelId = await _scenario.Hotel()
        });

    [Fact]
    public async Task The_registration_answers_the_session_of_the_pending_agency()
    {
        var request = Scenario.AgencyRequest([await _scenario.Document()]);

        var response = await _scenario.Client().PostAsJsonAsync("auth/register/agency", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var value = await Scenario.Value(response);
        Assert.False(string.IsNullOrEmpty(value.GetProperty("token").GetString()));
        Assert.Equal(Roles.AdminAgency, value.GetProperty("role").GetString());
        Assert.Equal(request.NameAgency, value.GetProperty("agencyName").GetString());
        Assert.Equal(AgencyStatus.Pending, value.GetProperty("agencyStatus").GetString());
        var profile = await Scenario.Value(await _scenario.Client(
            new Session(Guid.Empty, value.GetProperty("token").GetString()!)).GetAsync("Agency/me"));
        Assert.True(profile.GetProperty("registrationFee").GetDecimal() >= 0);
        Assert.Equal(3, profile.GetProperty("currency").GetString()!.Length);
    }

    [Fact]
    public async Task A_pending_agency_logs_in_and_reads_but_cannot_sell()
    {
        var request = Scenario.AgencyRequest();
        var agency = await _scenario.RegisteredAgency(request);

        var login = await Login(request);
        var offer = await CreateOffer(agency);
        var user = await _scenario.Client(agency).PostAsJsonAsync("UserAgency", new RegisterUserAgencyRequest
        {
            Email = $"{Scenario.Unique("user")}@tests.com", Password = "password", Name = "User",
            Role = Roles.EmployeeAgency
        });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(AgencyStatus.Pending, (await Scenario.Value(login)).GetProperty("agencyStatus").GetString());
        Assert.Equal(HttpStatusCode.OK, (await _scenario.Client(agency).GetAsync("Agency/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _scenario.Client(agency).GetAsync("HotelOffer")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, offer.StatusCode);
        Assert.Equal("The agency is pending approval", await Detail(offer));
        Assert.Equal(HttpStatusCode.Forbidden, user.StatusCode);
    }

    [Fact]
    public async Task A_pending_agency_completes_its_profile_and_documents()
    {
        var agency = await _scenario.RegisteredAgency();
        var client = _scenario.Client(agency);
        var profile = await Scenario.Value(await client.GetAsync("Agency/me"));

        var edit = await client.PutAsJsonAsync("Agency/me", new AgencyContactRequest
        {
            Address = "New address", Phone = profile.GetProperty("phone").GetString()!,
            ContactEmail = profile.GetProperty("contactEmail").GetString()!
        });
        var document = await _scenario.Document("TaxCertificate");
        var attach = await client.PostAsJsonAsync("Agency/me/documents",
            new AgencyDocumentsRequest { DocumentIds = [document] });
        var password = await client.PostAsJsonAsync("auth/changePassword",
            new ChangePasswordRequest { OldPassword = "password", NewPassword = "password2" });

        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, attach.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, password.StatusCode);
        var documents = await Scenario.Value(await client.GetAsync($"AgencyDocument?$filter=agencyId eq {agency.AgencyId}"));
        Assert.Equal(document, Assert.Single(documents.EnumerateArray()).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Documents_are_added_only_to_an_agency_not_approved_by_its_admin_or_managers()
    {
        var pending = await _scenario.RegisteredAgency();
        var approved = await _scenario.Agency();
        var employee = await _scenario.AgencyUser(approved, Roles.EmployeeAgency);
        var used = await _scenario.Document();
        (await _scenario.Client(pending).PostAsJsonAsync("Agency/me/documents",
            new AgencyDocumentsRequest { DocumentIds = [used] })).EnsureSuccessStatusCode();

        async Task<HttpStatusCode> Attach(Session session, Guid document) =>
            (await _scenario.Client(session).PostAsJsonAsync("Agency/me/documents",
                new AgencyDocumentsRequest { DocumentIds = [document] })).StatusCode;

        Assert.Equal(HttpStatusCode.Conflict, await Attach(approved, await _scenario.Document()));
        Assert.Equal(HttpStatusCode.Forbidden, await Attach(employee, await _scenario.Document()));
        Assert.Equal(HttpStatusCode.NotFound, await Attach(pending, used));
        Assert.Equal(HttpStatusCode.BadRequest, (await _scenario.Client(pending).PostAsJsonAsync("Agency/me/documents",
            new AgencyDocumentsRequest { DocumentIds = [] })).StatusCode);
    }

    [Fact]
    public async Task An_approved_agency_sells_with_its_open_session_and_the_approval_is_audited()
    {
        var agency = await _scenario.RegisteredAgency();
        var employee = await _scenario.AppEmployee();
        Assert.Equal(HttpStatusCode.Forbidden, (await CreateOffer(agency)).StatusCode);

        var approve = await _scenario.Client(employee).PostAsync($"AdminAgency/{agency.AgencyId}/approve", null);

        Assert.Equal(HttpStatusCode.NoContent, approve.StatusCode);
        // with its registration fee paid (#8)
        await _scenario.PayFee(agency);
        Assert.Equal(HttpStatusCode.Created, (await CreateOffer(agency)).StatusCode);
        var value = await Scenario.Value(await _scenario.Client(employee).GetAsync($"AdminAgency/{agency.AgencyId}"));
        Assert.Equal(AgencyStatus.Approved, value.GetProperty("status").GetString());
        Assert.Equal(employee.Id, value.GetProperty("reviewedById").GetGuid());
        var audit = await Scenario.Value(await _scenario.Client(employee)
            .GetAsync($"AdminAudit?$filter=targetId eq {agency.AgencyId} and action eq '{AuditActions.AgencyApproved}'"));
        Assert.Equal(1, audit.GetArrayLength());
    }

    [Fact]
    public async Task A_rejected_agency_logs_in_and_sees_the_reason()
    {
        var request = Scenario.AgencyRequest();
        var agency = await _scenario.RegisteredAgency(request);

        Assert.Equal(HttpStatusCode.NoContent,
            (await Reject(await _scenario.AppAdmin(), agency.AgencyId!.Value, "Missing license")).StatusCode);

        var login = await Scenario.Value(await Login(request));
        Assert.Equal(AgencyStatus.Rejected, login.GetProperty("agencyStatus").GetString());
        Assert.Equal("Missing license", login.GetProperty("rejectionReason").GetString());
        var profile = await Scenario.Value(await _scenario.Client(agency).GetAsync("Agency/me"));
        Assert.Equal("Missing license", profile.GetProperty("rejectionReason").GetString());
        var offer = await CreateOffer(agency);
        Assert.Equal(HttpStatusCode.Forbidden, offer.StatusCode);
        Assert.Equal("The agency was rejected: Missing license", await Detail(offer));
    }

    [Fact]
    public async Task Rejecting_needs_a_reason()
    {
        var id = await _scenario.PendingAgency();

        Assert.Equal(HttpStatusCode.BadRequest, (await Reject(await _scenario.AppAdmin(), id, "")).StatusCode);
    }

    [Fact]
    public async Task Only_a_pending_agency_is_reviewed()
    {
        var agency = await _scenario.Agency();
        var admin = await _scenario.AppAdmin();

        Assert.Equal(HttpStatusCode.Conflict,
            (await _scenario.Client(admin).PostAsync($"AdminAgency/{agency.AgencyId}/approve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Reject(admin, agency.AgencyId!.Value)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _scenario.Client(admin).PostAsync($"AdminAgency/{Guid.NewGuid()}/approve", null)).StatusCode);
    }

    [Fact]
    public async Task Only_the_users_of_the_app_review_agencies()
    {
        var id = await _scenario.PendingAgency();
        var agency = await _scenario.Agency();

        Assert.Equal(HttpStatusCode.Forbidden,
            (await _scenario.Client(agency).PostAsync($"AdminAgency/{id}/approve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Reject(await _scenario.Tourist(), id)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _scenario.Client().PostAsync($"AdminAgency/{id}/approve", null)).StatusCode);
    }

    [Fact]
    public async Task A_rejected_agency_is_fixed_and_sent_to_a_new_review()
    {
        var agency = await _scenario.RegisteredAgency();
        var client = _scenario.Client(agency);
        var admin = await _scenario.AppAdmin();
        await Reject(admin, agency.AgencyId!.Value);
        var document = await _scenario.Document("TaxCertificate");
        (await client.PostAsJsonAsync("Agency/me/documents", new AgencyDocumentsRequest { DocumentIds = [document] }))
            .EnsureSuccessStatusCode();

        var response = await client.PostAsync("Agency/me/resubmit", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(AgencyStatus.Pending, (await Scenario.Value(response)).GetProperty("status").GetString());
        var profile = await Scenario.Value(await client.GetAsync("Agency/me"));
        Assert.Equal(AgencyStatus.Pending, profile.GetProperty("status").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, profile.GetProperty("rejectionReason").ValueKind);
        Assert.Equal("The agency is pending approval", await Detail(await CreateOffer(agency)));
        Assert.Equal(HttpStatusCode.NoContent,
            (await _scenario.Client(admin).PostAsync($"AdminAgency/{agency.AgencyId}/approve", null)).StatusCode);
    }

    [Fact]
    public async Task Only_the_admin_of_a_rejected_agency_sends_it_to_a_new_review()
    {
        var pending = await _scenario.RegisteredAgency();
        var approved = await _scenario.Agency();
        var rejected = await _scenario.RegisteredAgency();
        await Reject(await _scenario.AppAdmin(), rejected.AgencyId!.Value);
        // a manager (of an approved agency: a pending one cannot add users yet); the role is checked first
        var manager = await _scenario.AgencyUser(approved, Roles.ManagerAgency);

        Assert.Equal(HttpStatusCode.Conflict, (await _scenario.Client(pending).PostAsync("Agency/me/resubmit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _scenario.Client(approved).PostAsync("Agency/me/resubmit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.Client(manager).PostAsync("Agency/me/resubmit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _scenario.Client(await _scenario.Tourist()).PostAsync("Agency/me/resubmit", null)).StatusCode);
    }

    [Fact]
    public async Task The_registration_takes_only_documents_of_no_agency()
    {
        var document = await _scenario.Document();
        await _scenario.PendingAgency(Scenario.AgencyRequest([document]));

        var reused = await _scenario.Client().PostAsJsonAsync("auth/register/agency", Scenario.AgencyRequest([document]));
        var unknown = await _scenario.Client().PostAsJsonAsync("auth/register/agency", Scenario.AgencyRequest([Guid.NewGuid()]));

        Assert.Equal(HttpStatusCode.NotFound, reused.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Theory]
    [InlineData("license.exe", "License")]
    [InlineData("license.pdf", "Passport")]
    public async Task Documents_are_pdf_or_images_of_a_known_type(string file, string type)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent("content"u8.ToArray()), "file", file);
        content.Add(new StringContent(type), "type");

        var response = await _scenario.Client().PostAsync("AgencyDocument", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Documents_are_read_only_by_their_agency_and_the_app()
    {
        var request = Scenario.AgencyRequest([await _scenario.Document()]);
        var id = await _scenario.PendingAgency(request);
        await _scenario.Client(await _scenario.AppAdmin()).PostAsync($"AdminAgency/{id}/approve", null);
        var own = await _scenario.Login(request.Email, request.Password) with { AgencyId = id };
        await _scenario.PayFee(own);
        var other = await _scenario.Agency();
        var filter = $"AgencyDocument?$filter=agencyId eq {id}";

        Assert.Equal(1, (await Scenario.Value(await _scenario.Client(await _scenario.AppEmployee()).GetAsync(filter))).GetArrayLength());
        Assert.Equal(1, (await Scenario.Value(await _scenario.Client(own).GetAsync(filter))).GetArrayLength());
        Assert.Equal(1, (await Scenario.Value(await _scenario.Client(await _scenario.AgencyUser(own, Roles.EmployeeAgency)).GetAsync(filter))).GetArrayLength());
        Assert.Equal(0, (await Scenario.Value(await _scenario.Client(other).GetAsync(filter))).GetArrayLength());
        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.Client(await _scenario.Tourist()).GetAsync(filter)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _scenario.Client().GetAsync(filter)).StatusCode);
    }

    [Fact]
    public async Task The_app_lists_the_pending_agencies_with_their_profile()
    {
        var request = Scenario.AgencyRequest([await _scenario.Document()]);
        var id = await _scenario.PendingAgency(request);

        var pending = await Scenario.Value(await _scenario.Client(await _scenario.AppEmployee())
            .GetAsync($"AdminAgency?$filter=status eq 'Pending' and id eq {id}"));

        Assert.Equal(1, pending.GetArrayLength());
        Assert.Equal(request.TaxId, pending[0].GetProperty("taxId").GetString());
        Assert.Equal(request.LegalName, pending[0].GetProperty("legalName").GetString());
        Assert.Equal(1, pending[0].GetProperty("documentCount").GetInt32());
    }

    [Fact]
    public async Task The_registration_requires_the_profile()
    {
        var request = Scenario.AgencyRequest();
        request.LegalName = "";
        request.Phone = "not a phone";
        request.Website = "ftp://agency";

        var response = await _scenario.Client().PostAsJsonAsync("auth/register/agency", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await Scenario.Value(response)).GetProperty("errors");
        Assert.True(errors.TryGetProperty("legalName", out _));
        Assert.True(errors.TryGetProperty("phone", out _));
        Assert.True(errors.TryGetProperty("website", out _));
    }

    [Fact]
    public async Task The_migration_approves_the_existing_agencies()
    {
        await using var context = await _factory.EmptyDatabase();
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync("20261215192811_Travelers");

        var id = Guid.NewGuid();
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Agencies" ("Id", "Name", "FaxNumber", "Address", "CreatedAt", "IsActive")
            VALUES ({id}, 'Agency', 1, 'Address', now(), true);
            """);

        await migrator.MigrateAsync();

        var agency = await context.Agencies.AsNoTracking().SingleAsync(a => a.Id == id);
        Assert.Equal(AgencyStatus.Approved, agency.Status);
        Assert.Equal("Agency", agency.LegalName);
        Assert.True(await context.AgencyFees.AnyAsync());

        await context.Database.EnsureDeletedAsync();
    }
}
