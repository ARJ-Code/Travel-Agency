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

    // the review of an agency (#4) and the new documents of a pending or rejected one
    public const string AgencyApproved = "AgencyApproved";
    public const string AgencyRejected = "AgencyRejected";
    public const string AgencyResubmitted = "AgencyResubmitted";

    // a new registration fee for agencies
    public const string AgencyFeeChanged = "AgencyFeeChanged";

    // commissions, settlements and payout accounts (#16)
    public const string CommissionRatesChanged = "CommissionRatesChanged";
    public const string AgencySettled = "AgencySettled";
    public const string SettlementPaid = "SettlementPaid";
    public const string PayoutAccountChanged = "PayoutAccountChanged";
    public const string PayoutAccountVerified = "PayoutAccountVerified";

    // a list with personal data (users, reserves) exported as CSV or Excel (#35)
    public const string ListExported = "ListExported";
}
