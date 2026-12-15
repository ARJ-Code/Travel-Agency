namespace TravelAgency.Core;

// The actions of the audit log (AuditEntry.Action)
public static class AuditActions
{
    // HotelActivated, HotelOfferDeactivated, PackageActivated, UserDeactivated, AgencyActivated...
    public static string Activation(string targetType, bool isActive) =>
        targetType + (isActive ? "Activated" : "Deactivated");

    // UserEdited...: the data changed (only the fields that changed, never a password)
    public static string Edited(string targetType) => targetType + "Edited";

    public const string UserPasswordSet = "UserPasswordSet";
}
