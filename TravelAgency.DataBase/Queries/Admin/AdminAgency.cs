using TravelAgency.Core;

namespace TravelAgency.DataBase.Queries.Admin;

// An agency as the users of the app see it in /AdminAgency: its whole profile, its review and its fee
public class AdminAgency : Entity
{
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

    // AgencyStatus (filter the pending ones with $filter=status eq 'Pending')
    public string Status { get; set; } = null!;

    public Guid? ReviewedById { get; set; }

    public DateTimeOffset? ReviewedAt { get; set; }

    public string? RejectionReason { get; set; }

    public decimal? RegistrationFee { get; set; }

    // when it paid the fee (#8): approved with a fee and without it, it only reads
    public DateTimeOffset? FeePaidAt { get; set; }

    public string? Currency { get; set; }

    public int DocumentCount { get; set; }

    public bool IsActive { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public int UserCount { get; set; }

    public int OfferCount { get; set; }

    // PayoutAccountStatus: where the platform pays it (#16) ($filter=payoutAccount eq 'Unverified')
    public string PayoutAccount { get; set; } = null!;

    // when it asked to be settled, until the app settles it ($filter=settlementRequestedAt ne null)
    public DateTimeOffset? SettlementRequestedAt { get; set; }
}
