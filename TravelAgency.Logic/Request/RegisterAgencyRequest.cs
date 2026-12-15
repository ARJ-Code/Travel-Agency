namespace TravelAgency.Logic.Request;

// The contact data and the public profile of an agency, which the agency itself edits (PUT /Agency/me)
public class AgencyContactRequest
{
    public string Address { get; set; } = null!;

    public string Phone { get; set; } = null!;

    public string ContactEmail { get; set; } = null!;

    public string? Website { get; set; }

    public string? Description { get; set; }

    public long? FaxNumber { get; set; }

    public Guid? LogoId { get; set; }
}

// PUT /AdminAgency/{id}: every field of the profile, the ones the app reviewed included (only AdminApp)
public class AdminAgencyRequest : AgencyContactRequest
{
    public string Name { get; set; } = null!;

    public string LegalName { get; set; } = null!;

    public string TaxId { get; set; } = null!;

    public string Country { get; set; } = null!;
}

// POST auth/register/agency: the agency with its profile, its admin (email, password, name) and the
// documents for its review, uploaded before with POST /AgencyDocument
public class RegisterAgencyRequest : AgencyContactRequest
{
    public string Email { get; set; } = null!;

    public string Password { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string NameAgency { get; set; } = null!;

    public string LegalName { get; set; } = null!;

    public string TaxId { get; set; } = null!;

    public string Country { get; set; } = null!;

    public List<Guid>? DocumentIds { get; set; }
}

// POST auth/agency/resubmit: the admin of a pending or rejected agency sends new documents, and the agency
// is reviewed again
public class AgencyResubmitRequest
{
    public string Email { get; set; } = null!;

    public string Password { get; set; } = null!;

    public List<Guid> DocumentIds { get; set; } = null!;
}

// POST /AdminAgency/{id}/reject
public class AgencyRejectRequest
{
    public string Reason { get; set; } = null!;
}

// PUT /Settings/agency-fee
public class AgencyFeeRequest
{
    public decimal Amount { get; set; }

    public string Currency { get; set; } = null!;
}
