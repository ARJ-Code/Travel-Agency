namespace TravelAgency.Core;

// The review of an agency by the app (Agency.Status): a new agency is Pending and its users cannot log in
// until a user of the app approves it; a rejected one can send new documents and be Pending again.
public static class AgencyStatus
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
}

// The kinds of documents an agency sends for its review (AgencyDocument.Type)
public static class AgencyDocumentTypes
{
    public const string License = "License";
    public const string RegistrationCertificate = "RegistrationCertificate";
    public const string TaxCertificate = "TaxCertificate";
    public const string Other = "Other";

    public static readonly string[] All = [License, RegistrationCertificate, TaxCertificate, Other];
}
