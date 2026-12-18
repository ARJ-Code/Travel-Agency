namespace TravelAgency.Logic.Response;

// POST /Agency/me/resubmit (and the registration, before its session): the agency waits for its review
public record AgencyRegistrationResponse(Guid AgencyId, string Name, string Status, decimal? RegistrationFee,
    string? Currency);

// GET and PUT /Agency/me: the whole profile, for the users of the agency
public class AgencyProfileResponse
{
    public Guid Id { get; set; }

    public string Name { get; set; } = null!;

    public string LegalName { get; set; } = null!;

    public string TaxId { get; set; } = null!;

    // ISO 3166-1 alpha-2 (null: registered before it was asked)
    public string? CountryCode { get; set; }

    public string Address { get; set; } = null!;

    public string Phone { get; set; } = null!;

    public string ContactEmail { get; set; } = null!;

    public string? Website { get; set; }

    public string? Description { get; set; }

    public long? FaxNumber { get; set; }

    public Guid? LogoId { get; set; }

    public string? LogoUrl { get; set; }

    public string Status { get; set; } = null!;

    // why the app rejected it, while it is rejected
    public string? RejectionReason { get; set; }

    public bool IsActive { get; set; }

    public decimal? RegistrationFee { get; set; }

    public string? Currency { get; set; }

    // approved, with a fee it has not paid yet: its users only read until it pays (#8)
    public bool FeePending { get; set; }

    public DateTimeOffset? FeePaidAt { get; set; }

    // its own cancellation policy, or null for the one of the platform (GET /Settings/cancellation-policy)
    public List<TravelAgency.Core.CancellationTier>? CancellationPolicy { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

// POST /Agency/me/fee/payment: the client pays it with Stripe.js and confirms it
// paid: a saved method was charged at once (no client secret to confirm)
public record AgencyFeePaymentResponse(string? ClientSecret, decimal Amount, string Currency, bool Paid);

// GET /Agency/{id}: what anyone sees of an approved, active agency
public record PublicAgencyResponse(Guid Id, string Name, string? Description, string? LogoUrl, string Address,
    string? CountryCode, string Phone, string ContactEmail, string? Website,
    // null: the one of the platform (GET /Settings/cancellation-policy)
    List<TravelAgency.Core.CancellationTier>? CancellationPolicy);

// POST /AgencyDocument
public record AgencyDocumentResponse(Guid Id, string Name, string Type);

// GET and PUT /Settings/agency-fee
public record AgencyFeeResponse(decimal Amount, string Currency, DateTimeOffset From);
