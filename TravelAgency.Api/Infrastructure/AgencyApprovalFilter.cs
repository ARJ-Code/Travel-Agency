using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using TravelAgency.Core;
using TravelAgency.Logic.Auth;
using TravelAgency.Logic;

namespace TravelAgency.Api.Infrastructure;

// The actions that the users of a pending or rejected agency can still use: their own account, the profile
// and the documents of the agency, and sending it to a new review.
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class AllowUnapprovedAgencyAttribute : Attribute;

// The users of an agency that is not approved yet log in and read, but every change (offers, packages,
// reserves, users of the agency...) answers 403 with the state of the review in detail, until the app
// approves it; the actions with AllowUnapprovedAgency are the exception.
public class AgencyApprovalFilter : IAsyncActionFilter
{
    private readonly AccountStatus _accountStatus;

    public AgencyApprovalFilter(AccountStatus accountStatus)
    {
        _accountStatus = accountStatus;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        var user = context.HttpContext.User.Identity?.IsAuthenticated == true
            ? SecurityService.User(context.HttpContext.User)
            : null;

        if (user is not null && Roles.IsAgency(user.Role) && !HttpMethods.IsGet(request.Method) &&
            !HttpMethods.IsHead(request.Method) &&
            !context.ActionDescriptor.EndpointMetadata.OfType<AllowUnapprovedAgencyAttribute>().Any())
        {
            var notApproved = await _accountStatus.NotApproved(user.Id);
            if (notApproved is not null)
            {
                // the same ProblemDetails as the errors of the services (ToProblem)
                var problem = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>()
                    .CreateProblemDetails(context.HttpContext, StatusCodes.Status403Forbidden, detail: notApproved);
                context.Result = new ObjectResult(problem) { StatusCode = StatusCodes.Status403Forbidden };
                return;
            }
        }

        await next();
    }
}
