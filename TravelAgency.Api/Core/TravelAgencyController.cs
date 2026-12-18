using System.Linq.Expressions;
using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.AspNetCore.OData.Query.Validator;
using Microsoft.OData;
using Microsoft.OData.Edm;
using Microsoft.OData.ModelBuilder;
using Microsoft.OData.UriParser;
using TravelAgency.Core;
using TravelAgency.Logic;
using TravelAgency.Logic.Exports;
using TravelAgency.Logic.Request;
using Microsoft.EntityFrameworkCore;
// ControllerBase.User is the ClaimsPrincipal of the request
using DomainUser = TravelAgency.Domain.Users.User;

namespace TravelAgency.Api.Core;

public abstract class TravelAgencyController : ControllerBase
{
    // 200 with the value, 204 without one, or the error as ProblemDetails (the message in "detail")
    protected IActionResult ToResponse<T>(ApiResponse<T> response)
    {
        if (!response.Ok) return ToProblem(response.Status, response.Message);

        return response.Value is null ? NoContent() : Ok(response.Value);
    }

    protected IActionResult ToResponse(ApiResponse response)
    {
        return response.Ok ? NoContent() : ToProblem(response.Status, response.Message);
    }

    // 201 with the created resource (usually its id)
    protected IActionResult ToCreated<T>(ApiResponse<T> response)
    {
        if (!response.Ok) return ToProblem(response.Status, response.Message);

        return StatusCode(StatusCodes.Status201Created, response.Value);
    }

    // a file to download, or the error
    protected IActionResult ToFile(ApiResponse<TravelAgency.Logic.Documents.FileDocument> response)
    {
        if (!response.Ok) return ToProblem(response.Status, response.Message);

        return File(response.Value!.Content, response.Value.ContentType, response.Value.FileName);
    }

    private ObjectResult ToProblem(HttpStatusCode status, string message)
    {
        return Problem(detail: message, statusCode: (int)status);
    }

    // pageSize: the page without $top and the largest $top (a small catalog can be read in one page)
    protected IActionResult OdataResponse<T>(ApiResponse<IQueryable<T>> response, ODataQueryOptions<T> options,
        Expression<Func<T, bool>>? filter = null, int? pageSize = null)
    {
        return OdataResponse(response, options, filter, false, pageSize);
    }

    protected IActionResult OdataSingleResponse<T>(ApiResponse<IQueryable<T>> response, ODataQueryOptions<T> options,
        Expression<Func<T, bool>>? filter = null)
    {
        return OdataResponse(response, options, filter, true, null);
    }

    // A page has DefaultPageSize elements without $top, and $top can ask for up to MaxPageSize.
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 100;

    // the page of a small catalog read whole (the countries): the most $top OData accepts at all, while
    // every other list keeps MaxPageSize
    public const int MaxCatalogPageSize = 300;

    // $expand can nest up to this many levels (the client uses 3: package -> hotelOffers -> hotel -> image)
    public const int MaxExpansionDepth = 4;

    // the nodes of $filter, $select... (OData allows 100 by default): the client filters the three kinds of
    // offers of a package with all(...) and the offers on sale (dated or not), which takes about 150
    public const int MaxNodeCount = 300;

    // With $count=true, the number of elements that match $filter (of every page) goes in this header.
    public const string TotalCountHeader = "X-Total-Count";

    private IActionResult OdataResponse<T>(ApiResponse<IQueryable<T>> response, ODataQueryOptions<T> options,
        Expression<Func<T, bool>>? filter, bool single, int? pageSize)
    {
        if (!response.Ok) return ToProblem(response.Status, response.Message);

        var source = response.Value!.Where(filter ?? (_ => true));

        IQueryable<object> query;
        try
        {
            options.Validate(new ODataValidationSettings
            {
                MaxTop = pageSize ?? MaxPageSize, MaxExpansionDepth = MaxExpansionDepth, MaxNodeCount = MaxNodeCount
            });

            var hidden = HiddenData(options.SelectExpand?.SelectExpandClause, options.Context.Model,
                IsUser(typeof(T)));
            if (hidden is not null) return ToProblem(HttpStatusCode.BadRequest, hidden);

            // without $top, the first page; the order is made stable (by key) whenever a page is taken
            var settings = new ODataQuerySettings { PageSize = options.Top is null && !single ? pageSize ?? DefaultPageSize : null };
            query = (IQueryable<object>)options.ApplyTo(source, settings);

            if (!single && options.Count?.Value == true)
            {
                var filtered = options.Filter is null
                    ? source
                    : (IQueryable<T>)options.Filter.ApplyTo(source, new ODataQuerySettings());
                Response.Headers[TotalCountHeader] = filtered.LongCount().ToString();
            }
        }
        catch (ODataException e)
        {
            // only the errors of the query itself; anything else is a server error
            return ToProblem(HttpStatusCode.BadRequest, Messages.InvalidQuery(e.Message));
        }

        if (!single) return Ok(query);

        var value = query.SingleOrDefault();
        return value is null ? ToProblem(HttpStatusCode.NotFound, Messages.ElementNotFound) : Ok(value);
    }

    // the most rows an export writes (#35), Export:MaxRows: over it, a 400 asking to narrow the filter
    public const int MaxExportRows = 50_000;

    // The rows of the current query of a list: $filter, $orderby, $select and $expand, and the page of $top and
    // $skip when they come (without them, every row of the filter), as CSV or Excel; the same permissions and
    // privacy rules as the list.
    // personalData: users or reserves, whose exports go to the audit log.
    protected async Task<IActionResult> ExportResponse<T>(ApiResponse<IQueryable<T>> response,
        ODataQueryOptions<T> options, ExportRequest export, string name, bool personalData = false)
    {
        if (!response.Ok) return ToProblem(response.Status, response.Message);

        var source = response.Value!;
        IQueryable query;
        long rows;
        try
        {
            options.Validate(new ODataValidationSettings
            {
                MaxTop = MaxCatalogPageSize, MaxExpansionDepth = MaxExpansionDepth, MaxNodeCount = MaxNodeCount
            });

            var hidden = HiddenData(options.SelectExpand?.SelectExpandClause, options.Context.Model,
                IsUser(typeof(T)));
            if (hidden is not null) return ToProblem(HttpStatusCode.BadRequest, hidden);

            var filtered = options.Filter is null
                ? source
                : (IQueryable<T>)options.Filter.ApplyTo(source, new ODataQuerySettings());
            rows = await filtered.LongCountAsync(HttpContext.RequestAborted);
            rows = Math.Max(0, rows - (options.Skip?.Value ?? 0));
            if (options.Top is not null) rows = Math.Min(rows, options.Top.Value);
            var limit = HttpContext.RequestServices.GetRequiredService<IConfiguration>()
                .GetValue("Export:MaxRows", MaxExportRows);
            if (rows > limit) return ToProblem(HttpStatusCode.BadRequest, Messages.ExportTooLarge(rows, limit));

            query = options.ApplyTo(source, new ODataQuerySettings(), AllowedQueryOptions.Count);
        }
        catch (ODataException e)
        {
            return ToProblem(HttpStatusCode.BadRequest, Messages.InvalidQuery(e.Message));
        }

        var user = CurrentUser;
        if (user is not null)
            await HttpContext.RequestServices.GetRequiredService<IExportLog>()
                .Exported(user, name, export.Format, rows, options.RawValues.Filter, personalData);

        var items = query as IAsyncEnumerable<object> ?? query.Cast<object>().ToAsyncEnumerable();
        var select = options.RawValues.Select;
        var empty = string.IsNullOrWhiteSpace(select)
            ? null
            : select.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        return new ExportResult(items, typeof(T), export, name, empty);
    }

    // the rows of a dashboard (or its summary, as one row) as CSV or Excel
    protected async Task<IActionResult> ExportRows<T>(ApiResponse<T> response, Func<T, IEnumerable<object>> rows,
        Type rowType, ExportRequest export, string name, bool personalData = false)
    {
        if (!response.Ok) return ToProblem(response.Status, response.Message);

        var items = rows(response.Value!).ToList();
        await HttpContext.RequestServices.GetRequiredService<IExportLog>()
            .Exported(CurrentUser!, name, export.Format, items.Count, null, personalData);
        return new ExportResult(items.ToAsyncEnumerable(), rowType, export, name);
    }

    public record ReservePerson(string Name, string IdentityDocument, string NationalityCode);

    // the people of a reserve the user can read (its tourist, its agency), as CSV or Excel
    protected async Task<IActionResult> ExportPeople<T>(ApiResponse<IQueryable<T>> reserves, Guid id,
        ExportRequest export) where T : TravelAgency.Domain.Payments.Reserve
    {
        if (!reserves.Ok) return ToProblem(reserves.Status, reserves.Message);

        var reserve = reserves.Value!.Where(r => r.Id == id);
        if (!await reserve.AnyAsync(HttpContext.RequestAborted))
            return ToProblem(HttpStatusCode.NotFound, Messages.ElementNotFound);

        var people = await reserve.SelectMany(r => r.UserIdentities).OrderBy(u => u.Name)
            .Select(u => new { u.Name, u.IdentityDocument, u.NationalityCode }).ToListAsync(HttpContext.RequestAborted);
        return await ExportRows(new ApiResponse<List<ReservePerson>>(people
                .Select(p => new ReservePerson(p.Name, p.IdentityDocument, p.NationalityCode)).ToList()),
            p => p, typeof(ReservePerson), export, "reserve-people", personalData: true);
    }

    // navigations that no query can expand: the reserves of offers, packages and identities (they are read
    // from /ReserveTourist and /ReserveTicket, with their permissions), the users of an agency, the
    // tourist of a reaction, the agency of an offer or a package (its legal data, review and fee are
    // private: its public profile is GET /Agency/{id}) and the documents of an agency
    private static readonly string[] HiddenNavigations = ["Reserves", "Users", "Tourist", "Agency", "Documents"];

    // Why a $select/$expand would expose private data, or null. Users (their email, their password
    // hash) only travel with an explicit $select, never the password.
    private static string? HiddenData(SelectExpandClause? clause, IEdmModel model, bool usersType)
    {
        if (clause is null) return null;

        if (usersType && clause.AllSelected)
            return Messages.UserFieldsNeedSelect;

        foreach (var item in clause.SelectedItems)
        {
            if (item is PathSelectItem { SelectedPath.LastSegment: PropertySegment property } &&
                property.Property.Name.Equals(nameof(DomainUser.Password), StringComparison.OrdinalIgnoreCase))
                return Messages.PasswordCannotBeSelected;

            if (item is not ExpandedNavigationSelectItem expanded) continue;

            var navigation = expanded.PathToNavigationProperty.OfType<NavigationPropertySegment>().Last()
                .NavigationProperty;
            if (HiddenNavigations.Contains(navigation.Name, StringComparer.OrdinalIgnoreCase))
                return Messages.CannotBeExpanded(navigation.Name);

            var target = model.GetAnnotationValue<ClrTypeAnnotation>(navigation.ToEntityType())?.ClrType;
            var nested = HiddenData(expanded.SelectAndExpand, model, target is not null && IsUser(target));
            if (nested is not null) return nested;
        }

        return null;
    }

    private static bool IsUser(Type type) => typeof(DomainUser).IsAssignableFrom(type);

    // The user of the token, which the authentication middleware already validated; null when the
    // request has no valid token (only possible in [AllowAnonymous] endpoints).
    protected UserBasic? CurrentUser => SecurityService.User(User);
}