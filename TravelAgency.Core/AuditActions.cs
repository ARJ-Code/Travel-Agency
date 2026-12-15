namespace TravelAgency.Core;

// The actions of the audit log (AuditEntry.Action)
public static class AuditActions
{
    // HotelActivated, HotelOfferDeactivated, PackageActivated, UserDeactivated, AgencyActivated...
    public static string Activation(string targetType, bool isActive) =>
        targetType + (isActive ? "Activated" : "Deactivated");
}
