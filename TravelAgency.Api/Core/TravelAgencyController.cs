using System.Linq.Expressions;
using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.OData;
using TravelAgency.Core;
using TravelAgency.Logic;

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

    private ObjectResult ToProblem(HttpStatusCode status, string message)
    {
        return Problem(detail: message, statusCode: (int)status);
    }

    protected IActionResult OdataResponse<T>(ApiResponse<IQueryable<T>> response, ODataQueryOptions<T> options,
        Expression<Func<T, bool>>? filter = null)
    {
        return OdataResponse(response, options, filter, false);
    }

    protected IActionResult OdataSingleResponse<T>(ApiResponse<IQueryable<T>> response, ODataQueryOptions<T> options,
        Expression<Func<T, bool>>? filter = null)
    {
        return OdataResponse(response, options, filter, true);
    }

    private IActionResult OdataResponse<T>(ApiResponse<IQueryable<T>> response, ODataQueryOptions<T> options,
        Expression<Func<T, bool>>? filter, bool single)
    {
        if (!response.Ok) return ToProblem(response.Status, response.Message);

        IQueryable<object> query;
        try
        {
            query = (IQueryable<object>)options.ApplyTo(response.Value!.Where(filter ?? (_ => true)));
        }
        catch (ODataException e)
        {
            // only the errors of the query itself; anything else is a server error
            return ToProblem(HttpStatusCode.BadRequest, $"Invalid query: {e.Message}");
        }

        if (!single) return Ok(query);

        var value = query.SingleOrDefault();
        return value is null ? ToProblem(HttpStatusCode.NotFound, "Not found element") : Ok(value);
    }

    // The user of the token, which the authentication middleware already validated; null when the
    // request has no valid token (only possible in [AllowAnonymous] endpoints).
    protected UserBasic? CurrentUser => SecurityService.User(User);
}