using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TravelAgency.Api.Core;
using TravelAgency.Core;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Api.Controllers.Auth;

[ApiController]
[Route("[controller]")]
public class AuthController : TravelAgencyController
{
    private readonly IAuthenticationService _authService;

    private readonly IAgencyService _agencyService;

    public AuthController(IAuthenticationService authService, IAgencyService agencyService)
    {
        _authService = authService;
        _agencyService = agencyService;
    }

    [HttpPost("login")]
    [EnableRateLimiting(ProgramServices.AuthRateLimit)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        return LoginResponse(await _authService.Login(request));
    }

    [HttpPost("register/tourist")]
    [EnableRateLimiting(ProgramServices.AuthRateLimit)]
    public async Task<IActionResult> RegisterTourist([FromBody] RegisterTouristRequest request)
    {
        return LoginResponse(await _authService.RegisterTourist(request));
    }

    [HttpPost("register/agency")]
    [EnableRateLimiting(ProgramServices.AuthRateLimit)]
    // the agency waits for the approval of the app: 201 without a session
    public async Task<IActionResult> RegisterAgency([FromBody] RegisterAgencyRequest request)
    {
        return ToCreated(await _agencyService.Register(request));
    }

    // the admin of a pending or rejected agency sends new documents for a new review
    [HttpPost("agency/resubmit")]
    [EnableRateLimiting(ProgramServices.AuthRateLimit)]
    public async Task<IActionResult> ResubmitAgency([FromBody] AgencyResubmitRequest request)
    {
        return ToResponse(await _agencyService.Resubmit(request));
    }

    [HttpPost("changePassword")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        var user = CurrentUser!;
        return ToResponse(await _authService.ChangePassword(request, user));
    }

    [HttpPost("renew")]
    [Authorize]
    public async Task<IActionResult> Renew()
    {
        var user = CurrentUser!;
        return LoginResponse(await _authService.Renew(user));
    }

    private IActionResult LoginResponse(ApiResponse<LoginResponse> response)
    {
        if (!response.Ok) return ToResponse(response);

        if (response.Value!.Role == Roles.AdminAgency || response.Value.Role == Roles.ManagerAgency ||
            response.Value.Role == Roles.EmployeeAgency)
            return ToResponse(new ApiResponse<LoginResponseAgency>((response.Value as LoginResponseAgency)!));
        if (response.Value!.Role == Roles.Tourist)
            return ToResponse(new ApiResponse<LoginResponseTourist>((response.Value as LoginResponseTourist)!));
        return ToResponse(response);
    }
}