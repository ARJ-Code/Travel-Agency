using TravelAgency.Core;

namespace TravelAgency.Logic.Core;

// Records the administrative actions. The entry is added to the context of the action, so the
// SaveChanges of the action saves it too (or neither is saved).
public interface IAuditLog
{
    void Record(UserBasic user, string action, string targetType, Guid targetId, Guid? agencyId = null,
        object? before = null, object? after = null);
}
