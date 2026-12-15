using TravelAgency.Core;

namespace TravelAgency.Domain.Audit;

// An administrative action: who did it, when, to what, and the data it changed. Saved in the same
// transaction as the action. Only ids, never secrets or personal data.
public class AuditEntry : Entity
{
    public AuditEntry(Guid userId, string userRole, string action, string targetType, Guid targetId)
    {
        UserId = userId;
        UserRole = userRole;
        Action = action;
        TargetType = targetType;
        TargetId = targetId;
    }

    // when it happened (UTC)
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    // the user who did it (SecurityService.AdminId for the admin of the configuration) and their role
    public Guid UserId { get; set; }

    public string UserRole { get; set; }

    // AuditActions
    public string Action { get; set; }

    // the kind of entity (Hotel, HotelOffer, Package, User, Agency...) and its id
    public string TargetType { get; set; }

    public Guid TargetId { get; set; }

    // the agency the target belongs to, which also sees the entry
    public Guid? AgencyId { get; set; }

    // JSON with what changed: { "before": {...}, "after": {...} }
    public string? Data { get; set; }
}
