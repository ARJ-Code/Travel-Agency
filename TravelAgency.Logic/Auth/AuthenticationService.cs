using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain;
using TravelAgency.Domain.Users;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Auth;

public class AuthenticationService : IAuthenticationService
{
    private readonly TravelAgencyContext _context;

    private readonly SecurityService _securityService;

    private readonly AccountStatus _accountStatus;

    private readonly ILogger<AuthenticationService> _logger;

    public AuthenticationService(TravelAgencyContext context, SecurityService securityService,
        AccountStatus accountStatus, ILogger<AuthenticationService> logger)
    {
        _context = context;
        _securityService = securityService;
        _accountStatus = accountStatus;
        _logger = logger;
    }

    public async Task<ApiResponse<LoginResponse>> Login(LoginRequest request)
    {
        var response = LoginAdmin(request);
        if (response.Ok) return response;

        // the same answer for an unknown email and a wrong password, so the emails cannot be discovered
        var user = await _context.Users.Where(u => u.Email == request.Email).SingleOrDefaultAsync();
        if (user is null || !SecurityService.CheckPassword(user.Password, request.Password))
        {
            // without the email or the password: a failed login is enough to watch for attacks
            _logger.LogWarning("Failed login");
            return new BadRequest<LoginResponse>(Messages.IncorrectCredentials);
        }

        // only after the password, so it does not reveal which emails exist
        var disabled = await _accountStatus.Disabled(user.Id);
        if (disabled is not null) return new Forbidden<LoginResponse>(disabled);

        return await LoginResponse(user.Id, user.Name, user.Role);
    }

    public async Task<ApiResponse<LoginResponse>> RegisterTourist(RegisterTouristRequest touristRequest)
    {
        var check = await CheckRegister(touristRequest.Email, touristRequest.Password);
        if (!check.Ok) return check.ConvertApiResponse<LoginResponse>();

        var identity = await Helpers.ManageUserIdentity(new[] { touristRequest.UserIdentity }, _context);

        _context.Add(new Tourist(touristRequest.Name, touristRequest.Email,
            SecurityService.EncryptPassword(touristRequest.Password), identity[0].Id));

        await _context.SaveChangesAsync();

        var user = await _context.Users.Where(u => u.Email == touristRequest.Email).SingleOrDefaultAsync();

        return await LoginResponse(user!.Id, user.Name, user.Role);
    }

    public async Task<ApiResponse<LoginResponse>> RegisterAgency(RegisterAgencyRequest agencyRequest)
    {
        if (await _context.Agencies.CountAsync(a => a.Name == agencyRequest.NameAgency) != 0)
            return new Conflict<LoginResponse>(Messages.AgencyExists);

        var check = await CheckRegister(agencyRequest.Email, agencyRequest.Password);
        if (!check.Ok) return check.ConvertApiResponse<LoginResponse>();

        _context.Add(new Agency(agencyRequest.NameAgency, agencyRequest.FaxNumber, agencyRequest.Address));
        await _context.SaveChangesAsync();

        var agency = await _context.Agencies.Where(a => a.Name == agencyRequest.NameAgency).SingleOrDefaultAsync();

        _context.Add(new UserAgency(agencyRequest.Name, agencyRequest.Email,
            SecurityService.EncryptPassword(agencyRequest.Password), Roles.AdminAgency, agency!.Id));
        await _context.SaveChangesAsync();

        var user = await _context.Users.Where(u => u.Email == agencyRequest.Email).SingleOrDefaultAsync();

        return await LoginResponse(user!.Id, user.Name, user.Role);
    }

    public async Task<ApiResponse<IdResponse>> RegisterUserAgency(RegisterUserAgencyRequest userAgencyRequest,
        UserBasic user)
    {
        if (user.Role != Roles.AdminAgency)
            return new Forbidden<IdResponse>(Messages.NotAdminOfAgency);

        var admin = await _context.UserAgencies.FindAsync(user.Id);
        if (admin is null) return new Forbidden<IdResponse>(Messages.NotAdminOfAgency);

        if (userAgencyRequest.Role != Roles.EmployeeAgency && userAgencyRequest.Role != Roles.ManagerAgency)
            return new BadRequest<IdResponse>(Messages.InvalidRole);

        var check = await CheckRegister(userAgencyRequest.Email, userAgencyRequest.Password);
        if (!check.Ok) return check.ConvertApiResponse<IdResponse>();

        var entity = new UserAgency(userAgencyRequest.Name, userAgencyRequest.Email,
            SecurityService.EncryptPassword(userAgencyRequest.Password), userAgencyRequest.Role,
            admin.AgencyId);

        _context.Add(entity);
        await _context.SaveChangesAsync();

        return new ApiResponse<IdResponse>(new IdResponse { Id = entity.Id });
    }

    public async Task<ApiResponse> RemoveUserAgency(Guid id, UserBasic userBasic)
    {
        if (userBasic.Role != Roles.AdminAgency)
            return new Forbidden(Messages.NotAdminOfAgency);

        var user = await _context.UserAgencies.FindAsync(id);
        if (user is null) return new NotFound(Messages.UserNotFound);

        var admin = await _context.UserAgencies.FindAsync(userBasic.Id);

        if (admin is null || user.AgencyId != admin.AgencyId)
            return new Forbidden(Messages.NotAdminOfAgency);

        if (admin.Id == user.Id)
            return new BadRequest(Messages.CannotDeleteYourself);

        _context.Remove(user);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    public async Task<ApiResponse<IdResponse>> RegisterUserApp(RegisterUserAppRequest userAppRequest,
        UserBasic user)
    {
        if (user.Role != Roles.AdminApp)
            return new Forbidden<IdResponse>(Messages.NotAdminOfApp);

        var check = await CheckRegister(userAppRequest.Email, userAppRequest.Password);
        if (!check.Ok) return check.ConvertApiResponse<IdResponse>();

        var entity = new User(userAppRequest.Name, userAppRequest.Email,
            SecurityService.EncryptPassword(userAppRequest.Password), Roles.EmployeeApp);

        _context.Add(entity);
        await _context.SaveChangesAsync();

        return new ApiResponse<IdResponse>(new IdResponse { Id = entity.Id });
    }

    public async Task<ApiResponse> RemoveUserApp(Guid id, UserBasic userBasic)
    {
        if (userBasic.Role != Roles.AdminApp)
            return new Forbidden(Messages.NotAdminOfApp);

        var user = await _context.Users.FindAsync(id);
        if (user is null) return new NotFound(Messages.UserNotFound);

        if (user.Role != Roles.EmployeeApp)
            return new BadRequest(Messages.CannotDeleteUserNotFromApp);

        _context.Remove(user);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    public async Task<ApiResponse<LoginResponse>> Renew(UserBasic user)
    {
        var disabled = await _accountStatus.Disabled(user.Id);
        if (disabled is not null) return new Forbidden<LoginResponse>(disabled);

        return await LoginResponse(user.Id, user.Name, user.Role);
    }

    public async Task<ApiResponse> ChangePassword(ChangePasswordRequest request, UserBasic userRequest)
    {
        var user = await _context.Users.FindAsync(userRequest.Id);
        if (user is null) return new NotFound(Messages.UserNotFound);

        if (!SecurityService.CheckPassword(user.Password, request.OldPassword))
            return new BadRequest(Messages.IncorrectPassword);

        var valid = CheckPassword(request.NewPassword);
        if (!valid.Ok) return valid;

        user.Password = SecurityService.EncryptPassword(request.NewPassword);

        _context.Update(user);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    private async Task<ApiResponse> CheckRegister(string email, string password)
    {
        if (await _context.Users.CountAsync(u => u.Email == email) != 0)
            return new Conflict(Messages.UserExists);

        return CheckPassword(password);
    }

    private static ApiResponse CheckPassword(string password) =>
        password.Length <= 5 ? new BadRequest(Messages.PasswordTooShort) : new ApiResponse();

    private ApiResponse<LoginResponse> LoginAdmin(LoginRequest request)
    {
        var (user, password) = _securityService.AdminCredentials();

        if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(password) || user != request.Email ||
            !SecurityService.SameSecret(password, request.Password))
            return new BadRequest<LoginResponse>();

        // a fixed id, so the admin keeps the same identity between logins and renewals
        return new ApiResponse<LoginResponse>(new LoginResponse(SecurityService.AdminId, "Admin",
            _securityService.JwtAuth(SecurityService.AdminId, "Admin", Roles.AdminApp), Roles.AdminApp));
    }

    private async Task<ApiResponse<LoginResponse>> LoginResponse(Guid id, string name, string role)
    {
        var version = await _context.Users.Where(u => u.Id == id).Select(u => u.SessionVersion).FirstOrDefaultAsync();
        var token = _securityService.JwtAuth(id, name, role, version);

        if (role == Roles.Tourist)
        {
            var user = await _context.Tourists.Include(x => x.UserIdentity).SingleOrDefaultAsync(x => x.Id == id);
            return new ApiResponse<LoginResponse>(new LoginResponseTourist(id, name, token, role, user!.UserIdentity));
        }

        if (role == Roles.AdminAgency || role == Roles.ManagerAgency || role == Roles.EmployeeAgency)
        {
            var user = await _context.UserAgencies.Include(x => x.Agency).SingleOrDefaultAsync(x => x.Id == id);
            return new ApiResponse<LoginResponse>(new LoginResponseAgency(id, name, token, role, user!.AgencyId,
                user!.Agency.Name, user!.Agency.FaxNumber));
        }

        return new ApiResponse<LoginResponse>(new LoginResponse(id, name, token, role));
    }
}