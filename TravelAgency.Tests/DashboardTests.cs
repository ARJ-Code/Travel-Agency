using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// The dashboards (#11, #12): the numbers of a known scenario, only for their readers
[Collection(nameof(ApiCollection))]
public class DashboardTests
{
    private readonly Scenario _scenario;

    public DashboardTests(ApiFactory factory)
    {
        _scenario = new Scenario(factory);
    }

    // a period that holds everything the test creates
    private static readonly string Period =
        $"from={Uri.EscapeDataString(DateTimeOffset.UtcNow.AddHours(-1).ToString("O"))}" +
        $"&to={Uri.EscapeDataString(DateTimeOffset.UtcNow.AddHours(2).ToString("O"))}";

    private string Url(string path, string? query = null) => $"dashboard/{path}?{_period}{(query is null ? "" : "&" + query)}";

    private readonly string _period = Period;

    private async Task<JsonElement> Get(Session session, string path, string? query = null)
    {
        var response = await _scenario.Client(session).GetAsync(Url(path, query));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await Scenario.Value(response);
    }

    private async Task<(decimal Online, decimal Counter)> Rates()
    {
        var value = await Scenario.Value(await _scenario.Client().GetAsync("Settings/commission-rates"));
        return (value.GetProperty("online").GetDecimal(), value.GetProperty("counter").GetDecimal());
    }

    private async Task<Guid> OnlineSale(Guid offer, int people)
    {
        var tourist = await _scenario.Tourist();
        var created = await _scenario.ReserveOffer(tourist, offer, people);
        (await _scenario.PayReserve(tourist, created)).EnsureSuccessStatusCode();
        return (await Scenario.Value(created)).GetProperty("id").GetGuid();
    }

    private async Task<Guid> CounterSale(Session seller, Guid offer)
    {
        var response = await _scenario.Client(seller).PostAsJsonAsync("ReserveTicket", new ReserveTicketRequest
        {
            Id = offer, IsSingleOffer = true, UserIdentity = Scenario.Identity(), UserIdentities = [Scenario.Identity()]
        });
        response.EnsureSuccessStatusCode();
        return (await Scenario.Value(response)).GetProperty("id").GetGuid();
    }

    // an online sale of 2 people x 100, a counter sale of 50 by an employee and one of 50 by the admin,
    // cancelled and refunded
    private async Task<(Session Admin, Session Employee, Guid OfferA, Guid OfferB)> Sales()
    {
        var admin = await _scenario.Agency();
        var employee = await _scenario.AgencyUser(admin, Roles.EmployeeAgency);
        var offerA = await _scenario.HotelOffer(admin, price: 100);
        var offerB = await _scenario.HotelOffer(admin, price: 50);

        await OnlineSale(offerA, 2);
        await CounterSale(employee, offerB);
        var cancelled = await CounterSale(admin, offerB);
        (await _scenario.Client(admin).PostAsJsonAsync($"ReserveTicket/{cancelled}/cancel", new CancelReserveRequest()))
            .EnsureSuccessStatusCode();

        return (admin, employee, offerA, offerB);
    }

    [Fact]
    public async Task The_summary_of_an_agency_matches_its_sales()
    {
        var (online, counter) = await Rates();
        var (admin, _, _, _) = await Sales();

        var summary = await Get(admin, "agency/summary");

        var current = summary.GetProperty("current");
        Assert.Equal(2, current.GetProperty("reserves").GetInt32());
        Assert.Equal(1, current.GetProperty("counterReserves").GetInt32());
        Assert.Equal(1, current.GetProperty("onlineReserves").GetInt32());
        Assert.Equal(3, current.GetProperty("people").GetInt32());
        Assert.Equal(300m, current.GetProperty("sales").GetDecimal());
        Assert.Equal(50m, current.GetProperty("refunds").GetDecimal());
        Assert.Equal(200m, current.GetProperty("onlineRevenue").GetDecimal());
        Assert.Equal(50m, current.GetProperty("counterRevenue").GetDecimal());
        Assert.Equal(250m, current.GetProperty("revenue").GetDecimal());
        var commission = Money.Round(200 * online / 100) + Money.Round(50 * counter / 100);
        Assert.Equal(commission, current.GetProperty("commission").GetDecimal());
        Assert.Equal(250m - commission, current.GetProperty("netRevenue").GetDecimal());
        Assert.Equal(125m, current.GetProperty("averageTicket").GetDecimal());
        Assert.Equal(0, summary.GetProperty("previous").GetProperty("reserves").GetInt32());
        Assert.Equal(0m, summary.GetProperty("previous").GetProperty("revenue").GetDecimal());
        Assert.Equal("USD", summary.GetProperty("currency").GetString());
    }

    [Fact]
    public async Task The_series_add_up_to_the_summary()
    {
        var (admin, _, _, _) = await Sales();

        var series = await Get(admin, "agency/sales-over-time", "interval=day");

        var points = series.GetProperty("points").EnumerateArray().ToList();
        Assert.InRange(points.Count, 1, 2);
        Assert.Equal(250m, points.Sum(p => p.GetProperty("revenue").GetDecimal()));
        Assert.Equal(200m, points.Sum(p => p.GetProperty("onlineRevenue").GetDecimal()));
        Assert.Equal(2, points.Sum(p => p.GetProperty("reserves").GetInt32()));
        Assert.Equal(1, (await Get(admin, "agency/sales-over-time", "interval=month")).GetProperty("points")
            .EnumerateArray().Count(p => p.GetProperty("reserves").GetInt32() > 0));
    }

    [Fact]
    public async Task The_rankings_of_an_agency_show_its_best_sellers_and_their_places()
    {
        var (admin, employee, offerA, offerB) = await Sales();

        var offers = (await Get(admin, "agency/top-offers")).GetProperty("items");
        Assert.Equal(2, offers.GetArrayLength());
        Assert.Equal(offerA, offers[0].GetProperty("id").GetGuid());
        Assert.Equal(200m, offers[0].GetProperty("revenue").GetDecimal());
        Assert.Equal(2, offers[0].GetProperty("people").GetInt32());
        Assert.Equal(8, offers[0].GetProperty("availablePlaces").GetInt32());
        Assert.Equal("hotel", offers[0].GetProperty("type").GetString());
        // the cancelled sale gave its place back
        Assert.Equal(offerB, offers[1].GetProperty("id").GetGuid());
        Assert.Equal(9, offers[1].GetProperty("availablePlaces").GetInt32());

        var packages = (await Get(admin, "agency/top-packages", "orderBy=reserves&top=1")).GetProperty("items");
        Assert.Equal(1, packages.GetArrayLength());
        Assert.True(packages[0].GetProperty("isSingleOffer").GetBoolean());
        Assert.Equal(1, packages[0].GetProperty("reserves").GetInt32());

        var employees = (await Get(admin, "agency/employees")).GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, employees.Count);
        var seller = employees.Single(e => e.GetProperty("id").GetGuid() == employee.Id);
        Assert.Equal(1, seller.GetProperty("tickets").GetInt32());
        Assert.Equal(50m, seller.GetProperty("revenue").GetDecimal());
        Assert.Equal(seller, employees[0]);
        Assert.Equal(0, employees.Single(e => e.GetProperty("id").GetGuid() == admin.Id).GetProperty("tickets").GetInt32());
    }

    [Fact]
    public async Task An_agency_sees_only_its_own_numbers()
    {
        var (admin, employee, _, _) = await Sales();
        var other = await _scenario.Agency();
        var manager = await _scenario.AgencyUser(admin, Roles.ManagerAgency);

        Assert.Equal(0, (await Get(other, "agency/summary")).GetProperty("current").GetProperty("reserves").GetInt32());
        Assert.Equal(0, (await Get(other, "agency/top-offers")).GetProperty("items").GetArrayLength());
        Assert.Equal(2, (await Get(manager, "agency/summary")).GetProperty("current").GetProperty("reserves").GetInt32());
        // the employees sell, they do not read the dashboard
        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.Client(employee).GetAsync(Url("agency/summary"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _scenario.Client(await _scenario.Tourist()).GetAsync(Url("agency/summary"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _scenario.Client().GetAsync(Url("agency/summary"))).StatusCode);
    }

    [Fact]
    public async Task The_app_reads_the_dashboard_of_any_agency()
    {
        var (admin, _, _, _) = await Sales();
        var app = await _scenario.AppEmployee();

        var missing = await _scenario.Client(app).GetAsync(Url("agency/summary"));
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);

        var summary = await Get(app, "agency/summary", $"agencyId={admin.AgencyId}");
        Assert.Equal(250m, summary.GetProperty("current").GetProperty("revenue").GetDecimal());
    }

    [Theory]
    [InlineData("interval=year")]
    [InlineData("orderBy=price")]
    [InlineData("top=0")]
    [InlineData("top=51")]
    public async Task Invalid_parameters_answer_400(string query)
    {
        var admin = await _scenario.Agency();

        var response = await _scenario.Client(admin).GetAsync(Url("agency/top-offers", query));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_period_too_long_or_backwards_answers_400()
    {
        var admin = await _scenario.Agency();
        string At(int days) => Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(days).ToString("O"));

        Assert.Equal(HttpStatusCode.BadRequest,
            (await _scenario.Client(admin).GetAsync($"dashboard/agency/summary?from={At(0)}&to={At(-1)}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _scenario.Client(admin).GetAsync($"dashboard/agency/sales-over-time?from={At(-500)}&to={At(0)}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await _scenario.Client(admin).GetAsync($"dashboard/agency/sales-over-time?interval=month&from={At(-500)}&to={At(0)}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _scenario.Client(admin).GetAsync("dashboard/agency/summary")).StatusCode);
    }

    private static int State(JsonElement summary, string state) => summary.GetProperty("agencies").EnumerateArray()
        .Single(s => s.GetProperty("state").GetString() == state).GetProperty("count").GetInt32();

    [Fact]
    public async Task The_app_summary_counts_the_new_agencies_and_the_platform_sales()
    {
        var app = await _scenario.AppAdmin();
        var before = await Get(app, "app/summary");
        var pendingBefore = await Get(app, "app/pending");

        await _scenario.PendingAgency();
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency, price: 80);
        await OnlineSale(offer, 1);

        var after = await Get(app, "app/summary");
        Assert.Equal(State(before, AgencyStates.Pending) + 1, State(after, AgencyStates.Pending));
        Assert.Equal(State(before, AgencyStates.Active) + 1, State(after, AgencyStates.Active));
        Assert.Equal(before.GetProperty("newAgencies").GetInt32() + 2, after.GetProperty("newAgencies").GetInt32());
        Assert.Equal(before.GetProperty("newTourists").GetInt32() + 1, after.GetProperty("newTourists").GetInt32());
        Assert.Equal(before.GetProperty("sales").GetProperty("onlineRevenue").GetDecimal() + 80,
            after.GetProperty("sales").GetProperty("onlineRevenue").GetDecimal());
        Assert.Equal(before.GetProperty("sales").GetProperty("onlineReserves").GetInt32() + 1,
            after.GetProperty("sales").GetProperty("onlineReserves").GetInt32());
        Assert.Equal(after.GetProperty("sales").GetProperty("commission").GetDecimal() +
                     after.GetProperty("platformRevenue").GetProperty("fees").GetDecimal(),
            after.GetProperty("platformRevenue").GetProperty("total").GetDecimal());

        var pendingAfter = await Get(app, "app/pending");
        Assert.Equal(pendingBefore.GetProperty("approvals").GetInt32() + 1, pendingAfter.GetProperty("approvals").GetInt32());
        var oldest = pendingAfter.GetProperty("oldestApprovals").EnumerateArray()
            .Select(a => a.GetProperty("createdAt").GetDateTimeOffset()).ToList();
        Assert.Equal(oldest.Order(), oldest);
    }

    [Fact]
    public async Task The_app_ranks_the_agencies_and_shows_the_activity()
    {
        var app = await _scenario.AppEmployee();
        var before = await Get(app, "app/activity", "interval=week");

        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency, price: 9000);
        await OnlineSale(offer, 1);

        var ranking = (await Get(app, "app/agencies", "top=5")).GetProperty("items");
        Assert.Equal(agency.AgencyId, ranking[0].GetProperty("id").GetGuid());
        Assert.Equal(9000m, ranking[0].GetProperty("revenue").GetDecimal());
        Assert.Equal(1, ranking[0].GetProperty("reserves").GetInt32());
        Assert.Equal(AgencyStates.Active, ranking[0].GetProperty("state").GetString());

        var after = await Get(app, "app/activity", "interval=week");
        int Sum(JsonElement series, string field) =>
            series.GetProperty("points").EnumerateArray().Sum(p => p.GetProperty(field).GetInt32());
        Assert.Equal(Sum(before, "reserves") + 1, Sum(after, "reserves"));
        Assert.Equal(Sum(before, "newAgencies") + 1, Sum(after, "newAgencies"));

        var catalog = await Get(app, "app/catalog", "top=50");
        Assert.True(catalog.GetProperty("hotels").GetArrayLength() > 0);
        var fees = await Get(app, "app/fees");
        Assert.True(fees.GetProperty("collected").GetInt32() >= 0);
    }

    [Fact]
    public async Task Only_the_app_reads_its_dashboard()
    {
        var agency = await _scenario.Agency();

        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.Client(agency).GetAsync(Url("app/summary"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _scenario.Client(await _scenario.Tourist()).GetAsync(Url("app/pending"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _scenario.Client().GetAsync(Url("app/summary"))).StatusCode);
    }
}
