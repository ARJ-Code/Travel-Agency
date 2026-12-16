using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain.Users;
using TravelAgency.Logic.Audit;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;

namespace TravelAgency.Logic.Auth;

public class AgencyUserService : IAgencyUserService
{
    private readonly TravelAgencyContext _context;

    private readonly AccountStatus _accountStatus;

    private readonly IAuditLog _audit;

    private readonly ILogger<AgencyUserService> _logger;

    public AgencyUserService(TravelAgencyContext context, AccountStatus accountStatus, IAuditLog audit,
        ILogger<AgencyUserService> logger)
    {
        _context = context;
        _accountStatus = accountStatus;
        _audit = audit;
        _logger = logger;
    }

    // an inactive user cannot log in nor use the tokens they have
    public async Task<ApiResponse> SetActive(Guid id, bool isActive, UserBasic user)
    {
        if (id == user.Id) return new BadRequest(Messages.CannotChangeYourOwnState);

        var check = await UserOfTheAgency(id, user);
        if (!check.Ok) return check.ConvertApiResponse();
        var target = check.Value!;

        if (target.IsActive == isActive) return new ApiResponse();

        target.IsActive = isActive;
        _audit.Record(user, AuditActions.Activation(nameof(User), isActive), nameof(User), id, target.AgencyId,
            new { IsActive = !isActive }, new { IsActive = isActive });
        await _context.SaveChangesAsync();
        _accountStatus.ForgetUser(id);

        _logger.LogInformation("User {TargetId} of agency {AgencyId} {State} by user {UserId}", id,
            target.AgencyId, isActive ? "activated" : "deactivated", user.Id);

        return new ApiResponse();
    }

    // name, email and role (manager or employee); a new email or role ends the sessions of the user
    public async Task<ApiResponse> Update(Guid id, UserAgencyRequest request, UserBasic user)
    {
        var check = await UserOfTheAgency(id, user);
        if (!check.Ok) return check.ConvertApiResponse();
        var target = check.Value!;

        if (request.Email != target.Email && await _context.Users.AnyAsync(u => u.Email == request.Email))
            return new Conflict(Messages.UserExists);

        var before = new { target.Name, target.Email, target.Role };
        var endSessions = request.Email != target.Email || request.Role != target.Role;
        target.Name = request.Name;
        target.Email = request.Email;
        target.Role = request.Role;
        if (endSessions) target.SessionVersion++;

        var after = new { target.Name, target.Email, target.Role };
        _audit.Record(user, AuditActions.Edited(nameof(User)), nameof(User), id, target.AgencyId,
            AuditLog.Changes(before, after), AuditLog.Changes(after, before));
        await _context.SaveChangesAsync();
        if (endSessions) _accountStatus.ForgetUser(id);

        _logger.LogInformation("User {TargetId} of agency {AgencyId} edited by user {UserId}", id,
            target.AgencyId, user.Id);

        return new ApiResponse();
    }

    // the sessions of the user end
    public async Task<ApiResponse> SetPassword(Guid id, AdminPasswordRequest request, UserBasic user)
    {
        var check = await UserOfTheAgency(id, user);
        if (!check.Ok) return check.ConvertApiResponse();
        var target = check.Value!;

        target.Password = SecurityService.EncryptPassword(request.Password);
        target.SessionVersion++;
        _audit.Record(user, AuditActions.UserPasswordSet, nameof(User), id, target.AgencyId);
        await _context.SaveChangesAsync();
        _accountStatus.ForgetUser(id);

        _logger.LogInformation("Password of user {TargetId} of agency {AgencyId} set by user {UserId}", id,
            target.AgencyId, user.Id);

        return new ApiResponse();
    }

    // a manager or employee of the agency of its admin (never the admin)
    private async Task<ApiResponse<UserAgency>> UserOfTheAgency(Guid id, UserBasic user)
    {
        if (user.Role != Roles.AdminAgency) return new Forbidden<UserAgency>(Messages.NotAdminOfAgency);

        var admin = await _context.UserAgencies.FindAsync(user.Id);
        if (admin is null) return new Forbidden<UserAgency>(Messages.NotAdminOfAgency);

        var target = await _context.UserAgencies.FirstOrDefaultAsync(u => u.Id == id);
        if (target is null) return new NotFound<UserAgency>(Messages.UserNotFound);

        if (target.AgencyId != admin.AgencyId) return new Forbidden<UserAgency>(Messages.NotAdminOfAgency);
        if (target.Role == Roles.AdminAgency) return new BadRequest<UserAgency>(Messages.RoleCannotChange);

        return new ApiResponse<UserAgency>(target);
    }
}
