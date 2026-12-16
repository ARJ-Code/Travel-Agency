using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain.Users;

namespace TravelAgency.Logic.Auth;

// Whether a user can work: they and their agency (if they have one) are active. Checked on login and
// on every request with a token (the JWT lasts 2 hours, so a deactivation must also cut the sessions
// already open). A pending or rejected agency logs in and reads, but only changes what its review needs
// until it is approved (NotApproved, checked by AgencyApprovalFilter). The states are cached for a minute to avoid a query per request; the changes made by
// this instance forget them at once, the ones of other instances take up to that minute.
public class AccountStatus
{
    private static readonly TimeSpan Duration = TimeSpan.FromMinutes(1);

    private readonly TravelAgencyContext _context;

    private readonly IMemoryCache _cache;

    public AccountStatus(TravelAgencyContext context, IMemoryCache cache)
    {
        _context = context;
        _cache = cache;
    }

    private record UserState(bool IsActive, Guid? AgencyId, int SessionVersion);

    private record AgencyState(bool IsActive, string Status, string? RejectionReason, bool FeePending, bool Overdue);

    // why the user cannot work (the message of the error), or null if they can; with the session version
    // of a token, also whether that session was ended (a new email, role or password)
    public async Task<string?> Disabled(Guid userId, int? sessionVersion = null)
    {
        // the admin of the configuration is not in the database
        if (userId == SecurityService.AdminId) return null;

        var user = await User(userId);
        if (user is null) return Messages.UserNotFound;
        if (!user.IsActive) return Messages.AccountDisabled;
        if (sessionVersion < user.SessionVersion) return Messages.SessionEnded;
        if (user.AgencyId is null) return null;

        var agency = await Agency(user.AgencyId.Value);
        return agency is null || !agency.IsActive ? Messages.AgencyDisabled : null;
    }

    // why the agency of the user cannot sell yet (pending or rejected), or null if it is approved or the
    // user has no agency
    public async Task<string?> NotApproved(Guid userId)
    {
        if (userId == SecurityService.AdminId) return null;

        var user = await User(userId);
        if (user?.AgencyId is null) return null;

        var agency = await Agency(user.AgencyId.Value);
        return agency?.Status switch
        {
            null => null,
            AgencyStatus.Approved when agency.FeePending => Messages.AgencyFeePending,
            AgencyStatus.Approved => agency.Overdue ? Messages.SettlementOverdue : null,
            AgencyStatus.Rejected => Messages.AgencyRejected(agency.RejectionReason ?? ""),
            _ => Messages.AgencyPendingApproval
        };
    }

    private Task<UserState?> User(Guid userId) =>
        _cache.GetOrCreateAsync(UserKey(userId), entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = Duration;
            return _context.Users.AsNoTracking().Where(u => u.Id == userId)
                .Select(u => new UserState(u.IsActive, u is UserAgency ? ((UserAgency)u).AgencyId : null,
                    u.SessionVersion))
                .FirstOrDefaultAsync();
        });

    private Task<AgencyState?> Agency(Guid agencyId) =>
        _cache.GetOrCreateAsync(AgencyKey(agencyId), entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = Duration;
            return _context.Agencies.AsNoTracking().Where(a => a.Id == agencyId)
                .Select(a => new AgencyState(a.IsActive, a.Status, a.RejectionReason,
                    a.Status == AgencyStatus.Approved && a.RegistrationFee > 0 && a.FeePaidAt == null,
                    _context.Settlements.Any(s => s.AgencyId == a.Id && s.Status == SettlementStatus.ChargePending &&
                                                  s.DueAt < DateTimeOffset.UtcNow)))
                .FirstOrDefaultAsync();
        });

    public void ForgetUser(Guid userId) => _cache.Remove(UserKey(userId));

    public void ForgetAgency(Guid agencyId) => _cache.Remove(AgencyKey(agencyId));

    private static string UserKey(Guid id) => $"account-status:user:{id}";

    private static string AgencyKey(Guid id) => $"account-status:agency:{id}";
}
