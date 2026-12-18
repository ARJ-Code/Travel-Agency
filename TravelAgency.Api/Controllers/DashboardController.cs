using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelAgency.Api.Core;
using TravelAgency.Core;
using TravelAgency.DataBase.Dashboards;
using TravelAgency.Logic.Dashboards;
using TravelAgency.Logic.Request;

namespace TravelAgency.Api.Controllers;

// The dashboard of an agency (#11): its admin and managers read it (its employees do not); the users of
// the app read the one of any agency with ?agencyId=. Every endpoint takes from/to (the last 30 days by
// default), and its /export the format of an export (#35).
[ApiController]
[Route("dashboard/agency")]
[Authorize]
public class AgencyDashboardController : TravelAgencyController
{
    private readonly IDashboardService _dashboards;

    public AgencyDashboardController(IDashboardService dashboards)
    {
        _dashboards = dashboards;
    }

    // confirmed reserves, people, revenue by channel, commission and average ticket, and the previous period
    [HttpGet("summary")]
    public async Task<IActionResult> Summary([FromQuery] DashboardRequest request) =>
        ToResponse(await _dashboards.AgencySummary(request, CurrentUser!));

    [HttpGet("summary/export")]
    public async Task<IActionResult> SummaryExport([FromQuery] DashboardRequest request, [FromQuery] ExportRequest export) =>
        await ExportRows(await _dashboards.AgencySummary(request, CurrentUser!), s => [s], typeof(AgencySummaryResponse),
            export, "agency-summary");

    // revenue and reserves per day, week or month, by channel
    [HttpGet("sales-over-time")]
    public async Task<IActionResult> SalesOverTime([FromQuery] DashboardRequest request) =>
        ToResponse(await _dashboards.AgencySales(request, CurrentUser!));

    [HttpGet("sales-over-time/export")]
    public async Task<IActionResult> SalesOverTimeExport([FromQuery] DashboardRequest request,
        [FromQuery] ExportRequest export) =>
        await ExportRows(await _dashboards.AgencySales(request, CurrentUser!), s => s.Points, typeof(SalesPoint),
            export, "agency-sales");

    // ?orderBy=revenue|reserves&top=10
    [HttpGet("top-packages")]
    public async Task<IActionResult> TopPackages([FromQuery] DashboardRequest request) =>
        ToResponse(await _dashboards.TopPackages(request, CurrentUser!));

    [HttpGet("top-packages/export")]
    public async Task<IActionResult> TopPackagesExport([FromQuery] DashboardRequest request, [FromQuery] ExportRequest export) =>
        await ExportRows(await _dashboards.TopPackages(request, CurrentUser!), s => s.Items, typeof(TopPackageRow),
            export, "top-packages");

    [HttpGet("top-offers")]
    public async Task<IActionResult> TopOffers([FromQuery] DashboardRequest request) =>
        ToResponse(await _dashboards.TopOffers(request, CurrentUser!));

    [HttpGet("top-offers/export")]
    public async Task<IActionResult> TopOffersExport([FromQuery] DashboardRequest request, [FromQuery] ExportRequest export) =>
        await ExportRows(await _dashboards.TopOffers(request, CurrentUser!), s => s.Items, typeof(TopOfferRow),
            export, "top-offers");

    // every user of the agency with the tickets, people and revenue they sold at the counter
    [HttpGet("employees")]
    public async Task<IActionResult> Employees([FromQuery] DashboardRequest request) =>
        ToResponse(await _dashboards.Employees(request, CurrentUser!));

    [HttpGet("employees/export")]
    public async Task<IActionResult> EmployeesExport([FromQuery] DashboardRequest request, [FromQuery] ExportRequest export) =>
        await ExportRows(await _dashboards.Employees(request, CurrentUser!), s => s.Items, typeof(EmployeeSalesRow),
            export, "employee-sales");
}

// The dashboard of the app (#12): an overview of the platform for its users
[ApiController]
[Route("dashboard/app")]
[Authorize(Policy = Policies.App)]
public class AppDashboardController : TravelAgencyController
{
    private readonly IDashboardService _dashboards;

    public AppDashboardController(IDashboardService dashboards)
    {
        _dashboards = dashboards;
    }

    // agencies by state, users by role, registrations, active offers and packages, platform sales and revenue
    [HttpGet("summary")]
    public async Task<IActionResult> Summary([FromQuery] DashboardRequest request) =>
        ToResponse(await _dashboards.AppSummary(request));

    [HttpGet("summary/export")]
    public async Task<IActionResult> SummaryExport([FromQuery] DashboardRequest request, [FromQuery] ExportRequest export) =>
        await ExportRows(await _dashboards.AppSummary(request), s => [s], typeof(AppSummaryResponse), export, "app-summary");

    // registration fees collected in the period, pending ones and the current fee
    [HttpGet("fees")]
    public async Task<IActionResult> Fees([FromQuery] DashboardRequest request) =>
        ToResponse(await _dashboards.Fees(request));

    [HttpGet("fees/export")]
    public async Task<IActionResult> FeesExport([FromQuery] DashboardRequest request, [FromQuery] ExportRequest export) =>
        await ExportRows(await _dashboards.Fees(request), s => [s], typeof(FeesResponse), export, "fees");

    // the agencies that sold the most in the period (?orderBy=revenue|reserves&top=10)
    [HttpGet("agencies")]
    public async Task<IActionResult> Agencies([FromQuery] DashboardRequest request) =>
        ToResponse(await _dashboards.Agencies(request));

    [HttpGet("agencies/export")]
    public async Task<IActionResult> AgenciesExport([FromQuery] DashboardRequest request, [FromQuery] ExportRequest export) =>
        await ExportRows(await _dashboards.Agencies(request), s => s.Items, typeof(AgencyRankingRow), export,
            "agency-ranking");

    // registrations, reserves and revenue per day, week or month
    [HttpGet("activity")]
    public async Task<IActionResult> Activity([FromQuery] DashboardRequest request) =>
        ToResponse(await _dashboards.Activity(request));

    [HttpGet("activity/export")]
    public async Task<IActionResult> ActivityExport([FromQuery] DashboardRequest request, [FromQuery] ExportRequest export) =>
        await ExportRows(await _dashboards.Activity(request), s => s.Points, typeof(ActivityPoint), export, "activity");

    // what needs an action: agencies waiting for approval (oldest first), payout accounts, settlements
    [HttpGet("pending")]
    public async Task<IActionResult> Pending() => ToResponse(await _dashboards.Pending());

    // the hotels, excursions and flights in the most active offers (?top=10)
    [HttpGet("catalog")]
    public async Task<IActionResult> Catalog([FromQuery] DashboardRequest request) =>
        ToResponse(await _dashboards.Catalog(request));
}
