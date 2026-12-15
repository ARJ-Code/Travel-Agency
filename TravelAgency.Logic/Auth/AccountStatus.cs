using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain.Users;

namespace TravelAgency.Logic.Auth;

// Whether a user can work: they and their agency (if they have one) are active. Checked on login and
// on every request with a token (the JWT lasts 2 hours, so a deactivation must also cut the sessions
// already open). The states are cached for a minute to avoid a query per request; the changes made by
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

    // why the user cannot work (the message of the error), or null if they can; with the session version
    // of a token, also whether that session was ended (a new email, role or password)
    public async Task<string?> Disabled(Guid userId, int? sessionVersion = null)
    {
        // the admin of the configuration is not in the database
        if (userId == SecurityService.AdminId) return null;

        var user = await _cache.GetOrCreateAsync(UserKey(userId), entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = Duration;
            return _context.Users.AsNoTracking().Where(u => u.Id == userId)
                .Select(u => new UserState(u.IsActive, u is UserAgency ? ((UserAgency)u).AgencyId : null,
                    u.SessionVersion))
                .FirstOrDefaultAsync();
        });

        if (user is null) return Messages.UserNotFound;
        if (!user.IsActive) return Messages.AccountDisabled;
        if (sessionVersion < user.SessionVersion) return Messages.SessionEnded;
        if (user.AgencyId is null) return null;

        var agencyActive = await _cache.GetOrCreateAsync(AgencyKey(user.AgencyId.Value), entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = Duration;
            return _context.Agencies.Where(a => a.Id == user.AgencyId).Select(a => a.IsActive).FirstOrDefaultAsync();
        });

        return agencyActive ? null : Messages.AgencyDisabled;
    }

    public void ForgetUser(Guid userId) => _cache.Remove(UserKey(userId));

    public void ForgetAgency(Guid agencyId) => _cache.Remove(AgencyKey(agencyId));

    private static string UserKey(Guid id) => $"account-status:user:{id}";

    private static string AgencyKey(Guid id) => $"account-status:agency:{id}";
}
