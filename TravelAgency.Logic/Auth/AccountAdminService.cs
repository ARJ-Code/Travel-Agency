using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain;
using TravelAgency.Domain.Users;
using TravelAgency.DataBase.Queries.Admin;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;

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

    // The admin of the app edits any user; an employee of the app only the ones that are not users of the
    // app (tourists and agency users). A new email or role ends the sessions of the user.
    public async Task<ApiResponse<AdminUser>> UpdateUser(Guid id, AdminUserRequest request, UserBasic user)
    {
        var check = await EditableUser(id, user);
        if (!check.Ok) return check.ConvertApiResponse<AdminUser>();
        var target = check.Value!;

        if (request.Role is not null && request.Role != target.Role &&
            (target is not UserAgency || target.Role == Roles.AdminAgency))
            return new BadRequest<AdminUser>(Messages.RoleCannotChange);

        if (request.UserIdentity is not null && target is not Tourist)
            return new BadRequest<AdminUser>(Messages.OnlyTouristsHaveIdentity);

        if (request.Email != target.Email && await _context.Users.AnyAsync(u => u.Email == request.Email))
            return new Conflict<AdminUser>(Messages.UserExists);

        var before = new { target.Name, target.Email, target.Role, IdentityId = (target as Tourist)?.UserIdentityId };

        // first the identity, which can be refused (and saves a new one)
        if (request.UserIdentity is not null)
        {
            var identity = await Helpers.ChangeTouristIdentity((Tourist)target, request.UserIdentity, _context);
            if (!identity.Ok) return identity.ConvertApiResponse<AdminUser>();
        }

        var endSessions = request.Email != target.Email || (request.Role ?? target.Role) != target.Role;
        target.Name = request.Name;
        target.Email = request.Email;
        target.Role = request.Role ?? target.Role;
        if (endSessions) target.SessionVersion++;

        var after = new { target.Name, target.Email, target.Role, IdentityId = (target as Tourist)?.UserIdentityId };
        _audit.Record(user, AuditActions.Edited(nameof(User)), nameof(User), id, (target as UserAgency)?.AgencyId,
            Changes(before, after), Changes(after, before));
        await _context.SaveChangesAsync();
        if (endSessions) _accountStatus.ForgetUser(id);

        _logger.LogInformation("User {TargetId} edited by user {UserId}", id, user.Id);

        var agencyName = target is UserAgency agencyUser
            ? await _context.Agencies.Where(a => a.Id == agencyUser.AgencyId).Select(a => a.Name).FirstAsync()
            : null;
        return new ApiResponse<AdminUser>(new AdminUser
        {
            Id = target.Id, Name = target.Name, Email = target.Email, Role = target.Role, IsActive = target.IsActive,
            CreatedAt = target.CreatedAt, AgencyId = (target as UserAgency)?.AgencyId, AgencyName = agencyName
        });
    }

    // the same permissions as editing; the sessions of the user end
    public async Task<ApiResponse> SetUserPassword(Guid id, AdminPasswordRequest request, UserBasic user)
    {
        var check = await EditableUser(id, user);
        if (!check.Ok) return check.ConvertApiResponse();
        var target = check.Value!;

        target.Password = SecurityService.EncryptPassword(request.Password);
        target.SessionVersion++;
        _audit.Record(user, AuditActions.UserPasswordSet, nameof(User), id, (target as UserAgency)?.AgencyId);
        await _context.SaveChangesAsync();
        _accountStatus.ForgetUser(id);

        _logger.LogInformation("Password of user {TargetId} set by user {UserId}", id, user.Id);

        return new ApiResponse();
    }

    private async Task<ApiResponse<User>> EditableUser(Guid id, UserBasic user)
    {
        if (user.Role is not (Roles.AdminApp or Roles.EmployeeApp))
            return new Forbidden<User>(Messages.NotAdminOfApp);

        var target = await _context.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (target is null) return new NotFound<User>(Messages.UserNotFound);

        if (target.Role is (Roles.AdminApp or Roles.EmployeeApp) && user.Role != Roles.AdminApp)
            return new Forbidden<User>(Messages.NotAdminOfApp);

        return new ApiResponse<User>(target);
    }

    // the properties of the first that differ from the second (for the audit log)
    private static Dictionary<string, object?> Changes(object first, object second) =>
        first.GetType().GetProperties()
            .Where(p => !Equals(p.GetValue(first), p.GetValue(second)))
            .ToDictionary(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name), p => p.GetValue(first));
}
