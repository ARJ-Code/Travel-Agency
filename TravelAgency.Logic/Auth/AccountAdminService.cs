using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain;
using TravelAgency.Domain.Users;
using TravelAgency.Logic.Core;

namespace TravelAgency.Logic.Auth;

public class AccountAdminService : IAccountAdminService
{
    private readonly TravelAgencyContext _context;

    private readonly AccountStatus _accountStatus;

    private readonly IAuditLog _audit;

    private readonly ILogger<AccountAdminService> _logger;

    public AccountAdminService(TravelAgencyContext context, AccountStatus accountStatus, IAuditLog audit,
        ILogger<AccountAdminService> logger)
    {
        _context = context;
        _accountStatus = accountStatus;
        _audit = audit;
        _logger = logger;
    }

    // the users of the app switch agency users and tourists; only the admin of the app switches the
    // users of the app; nobody switches themselves
    public async Task<ApiResponse> SetUserActive(Guid id, bool isActive, UserBasic user)
    {
        if (user.Role is not (Roles.AdminApp or Roles.EmployeeApp))
            return new Forbidden(Messages.NotAdminOfApp);

        if (id == user.Id) return new BadRequest(Messages.CannotChangeYourOwnState);

        var target = await _context.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (target is null) return new NotFound(Messages.UserNotFound);

        if (target.Role is (Roles.AdminApp or Roles.EmployeeApp) && user.Role != Roles.AdminApp)
            return new Forbidden(Messages.NotAdminOfApp);

        if (target.IsActive == isActive) return new ApiResponse();

        target.IsActive = isActive;
        _audit.Record(user, AuditActions.Activation(nameof(User), isActive), nameof(User), id,
            (target as UserAgency)?.AgencyId, new { IsActive = !isActive }, new { IsActive = isActive });
        await _context.SaveChangesAsync();
        _accountStatus.ForgetUser(id);

        _logger.LogInformation("User {TargetId} {State} by user {UserId}", id,
            isActive ? "activated" : "deactivated", user.Id);

        return new ApiResponse();
    }

    // an inactive agency blocks all its users and stops selling its offers
    public async Task<ApiResponse> SetAgencyActive(Guid id, bool isActive, UserBasic user)
    {
        if (user.Role is not (Roles.AdminApp or Roles.EmployeeApp))
            return new Forbidden(Messages.NotAdminOfApp);

        var agency = await _context.Agencies.FindAsync(id);
        if (agency is null) return new NotFound(Messages.AgencyNotFound);

        if (agency.IsActive == isActive) return new ApiResponse();

        agency.IsActive = isActive;
        _audit.Record(user, AuditActions.Activation(nameof(Agency), isActive), nameof(Agency), id, id,
            new { IsActive = !isActive }, new { IsActive = isActive });
        await _context.SaveChangesAsync();
        _accountStatus.ForgetAgency(id);

        _logger.LogInformation("Agency {AgencyId} {State} by user {UserId}", id,
            isActive ? "activated" : "deactivated", user.Id);

        return new ApiResponse();
    }
}
