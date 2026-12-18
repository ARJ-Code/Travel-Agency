using TravelAgency.Core;
using TravelAgency.Domain.Images;
using TravelAgency.Domain.Users;

namespace TravelAgency.Domain;

public class Agency : Entity, IActivatable
{
    public Agency(string name, string address)
    {
        Name = name;
        Address = address;
    }

    // the commercial name, unique
    public string Name { get; set; }

    // the legal data the app reviews (#4): only the admin of the app changes them once registered
    public string LegalName { get; set; } = "";

    public string TaxId { get; set; } = "";

    // ISO 3166-1 alpha-2; null only for the agencies registered before it was asked
    public string? CountryCode { get; set; }

    public Country? Country { get; set; }

    // the contact data and the public profile, which the agency keeps up to date
    public string Address { get; set; }

    public string Phone { get; set; } = "";

    public string ContactEmail { get; set; } = "";

    public string? Website { get; set; }

    public string? Description { get; set; }

    public long? FaxNumber { get; set; }

    public Guid? LogoId { get; set; }

    public Image? Logo { get; set; }

    // when it was created (UTC)
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    // an inactive agency blocks all its users and its offers are not sold
    public bool IsActive { get; set; } = true;

    // AgencyStatus: its users log in only when it is Approved
    public string Status { get; set; } = AgencyStatus.Pending;

    // the user of the app who approved or rejected it, when, and why it was rejected
    public Guid? ReviewedById { get; set; }

    public DateTimeOffset? ReviewedAt { get; set; }

    public string? RejectionReason { get; set; }

    // the fee it has to pay to join, as it was when it registered (#5)
    public decimal? RegistrationFee { get; set; }

    public string? Currency { get; set; }

    // when it paid its registration fee (#8); an approved agency with a fee works only after paying it
    public DateTimeOffset? FeePaidAt { get; set; }

    // its own cancellation policy (#15), or null for the one of the platform
    public List<CancellationTier>? CancellationPolicy { get; set; }

    // the customer of the agency in Stripe, for its saved payment methods
    public string? StripeCustomerId { get; set; }

    // when its admin asked to be settled before the end of the month (#16), until the app settles it
    public DateTimeOffset? SettlementRequestedAt { get; set; }

    public bool FeePending() => Status == AgencyStatus.Approved && RegistrationFee > 0 && FeePaidAt is null;

    public ICollection<UserAgency> Users { get; set; } = null!;

    // the documents of the review: private (only the agency and the app read them)
    public ICollection<AgencyDocument> Documents { get; set; } = null!;

    public UserAgency Admin()
    {
        return Users.First(u => u.Role == Roles.AdminAgency);
    }

    public ICollection<UserAgency> Managers()
    {
        return Users.Where(u => u.Role == Roles.ManagerAgency).ToList();
    }

    public ICollection<UserAgency> Employees()
    {
        return Users.Where(u => u.Role == Roles.EmployeeAgency).ToList();
    }
}
