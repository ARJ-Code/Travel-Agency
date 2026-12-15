using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// A new agency registers with its profile and documents and waits, without a session, until a user of the
// app approves it; a rejected one sends new documents and waits again.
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

    [Fact]
    public async Task The_registration_answers_the_pending_agency_without_a_session()
    {
        var request = Scenario.AgencyRequest([await _scenario.Document()]);

        var response = await _scenario.Client().PostAsJsonAsync("auth/register/agency", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var value = await Scenario.Value(response);
        Assert.Equal(AgencyStatus.Pending, value.GetProperty("status").GetString());
        Assert.Equal(request.NameAgency, value.GetProperty("name").GetString());
        Assert.False(value.TryGetProperty("token", out _));
        Assert.True(value.GetProperty("registrationFee").GetDecimal() >= 0);
        Assert.Equal(3, value.GetProperty("currency").GetString()!.Length);
    }

    [Fact]
    public async Task A_pending_agency_cannot_log_in()
    {
        var request = Scenario.AgencyRequest();
        await _scenario.PendingAgency(request);

        var response = await Login(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("The agency is pending approval", await Detail(response));
    }

    [Fact]
    public async Task An_approved_agency_logs_in_and_the_approval_is_audited()
    {
        var request = Scenario.AgencyRequest();
        var id = await _scenario.PendingAgency(request);
        var employee = await _scenario.AppEmployee();

        var approve = await _scenario.Client(employee).PostAsync($"AdminAgency/{id}/approve", null);

        Assert.Equal(HttpStatusCode.NoContent, approve.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(request)).StatusCode);
        var agency = await Scenario.Value(await _scenario.Client(employee).GetAsync($"AdminAgency/{id}"));
        Assert.Equal(AgencyStatus.Approved, agency.GetProperty("status").GetString());
        Assert.Equal(employee.Id, agency.GetProperty("reviewedById").GetGuid());
        var audit = await Scenario.Value(await _scenario.Client(employee)
            .GetAsync($"AdminAudit?$filter=targetId eq {id} and action eq '{AuditActions.AgencyApproved}'"));
        Assert.Equal(1, audit.GetArrayLength());
    }

    [Fact]
    public async Task A_rejected_agency_cannot_log_in_and_sees_the_reason()
    {
        var request = Scenario.AgencyRequest();
        var id = await _scenario.PendingAgency(request);

        Assert.Equal(HttpStatusCode.NoContent, (await Reject(await _scenario.AppAdmin(), id, "Missing license")).StatusCode);

        var login = await Login(request);
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Equal("The agency was rejected: Missing license", await Detail(login));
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
    public async Task A_rejected_agency_resubmits_documents_and_is_pending_again()
    {
        var request = Scenario.AgencyRequest();
        var id = await _scenario.PendingAgency(request);
        var admin = await _scenario.AppAdmin();
        await Reject(admin, id);
        var document = await _scenario.Document("TaxCertificate");

        var response = await _scenario.Client().PostAsJsonAsync("auth/agency/resubmit", new AgencyResubmitRequest
        {
            Email = request.Email, Password = request.Password, DocumentIds = [document]
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(AgencyStatus.Pending, (await Scenario.Value(response)).GetProperty("status").GetString());
        Assert.Equal("The agency is pending approval", await Detail(await Login(request)));
        var documents = await Scenario.Value(await _scenario.Client(admin).GetAsync($"AgencyDocument?$filter=agencyId eq {id}"));
        Assert.Equal(document, documents[0].GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.NoContent,
            (await _scenario.Client(admin).PostAsync($"AdminAgency/{id}/approve", null)).StatusCode);
    }

    [Fact]
    public async Task Resubmitting_needs_the_credentials_of_a_not_approved_agency()
    {
        var request = Scenario.AgencyRequest();
        await _scenario.PendingAgency(request);
        var approved = await _scenario.Agency();
        var approvedEmail = (await Scenario.Value(await _scenario.Client(approved).GetAsync("Agency/me")))
            .GetProperty("contactEmail").GetString()!;

        var wrong = await _scenario.Client().PostAsJsonAsync("auth/agency/resubmit", new AgencyResubmitRequest
        {
            Email = request.Email, Password = "wrong-password", DocumentIds = [await _scenario.Document()]
        });
        var alreadyApproved = await _scenario.Client().PostAsJsonAsync("auth/agency/resubmit", new AgencyResubmitRequest
        {
            Email = approvedEmail, Password = "password", DocumentIds = [await _scenario.Document()]
        });

        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, alreadyApproved.StatusCode);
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
        var own = await _scenario.Login(request.Email, request.Password);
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
