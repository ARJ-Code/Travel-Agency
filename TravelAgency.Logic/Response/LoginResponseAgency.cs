namespace TravelAgency.Logic.Response;

public class LoginResponseAgency : LoginResponse
{
    public LoginResponseAgency(Guid id, string name, string token, string role, Guid agencyId, string agencyName,
        long? faxNumber, string agencyStatus, string? rejectionReason)
        : base(id, name, token, role)
    {
        AgencyId = agencyId;
        AgencyName = agencyName;
        FaxNumber = faxNumber;
        AgencyStatus = agencyStatus;
        RejectionReason = rejectionReason;
    }

    public Guid AgencyId { get; set; }

    public string AgencyName { get; set; }

    public long? FaxNumber { get; set; }

    // Pending, Approved or Rejected: until it is approved its users only read, and edit their account, the
    // profile and the documents of the agency
    public string AgencyStatus { get; set; }

    public string? RejectionReason { get; set; }

    // approved with its registration fee unpaid (#8): it only reads until its admin pays it
    public bool FeePending { get; set; }

    public decimal? RegistrationFee { get; set; }

    public string? Currency { get; set; }
}