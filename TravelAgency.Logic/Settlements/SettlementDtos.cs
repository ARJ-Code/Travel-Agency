namespace TravelAgency.Logic.Settlements;

// POST /Settlement/{id}/paid: the transfer the platform made to the agency
public class SettlementPaidRequest
{
    public string Reference { get; set; } = "";
}

// PUT /Agency/me/payout-account: where the platform pays the agency (the password of its admin confirms it)
public class PayoutAccountRequest
{
    public string Holder { get; set; } = "";
    public string Bank { get; set; } = "";
    public string AccountNumber { get; set; } = "";
    public string Currency { get; set; } = "";
    public string Password { get; set; } = "";
}

// PUT /Settings/commission-rates (percent): the counter one lower than the online one
public class CommissionRatesRequest
{
    public decimal Online { get; set; }
    public decimal Counter { get; set; }
}

public record CommissionRatesResponse(decimal Online, decimal Counter);

public record PayoutAccountResponse(string Holder, string Bank, string AccountNumber, string Currency, bool Verified,
    DateTimeOffset UpdatedAt);

// the balance of an agency in one currency: what is not settled yet, and the settlements not paid yet
public record CurrencyBalance(string Currency, decimal Unsettled, decimal PayoutPending, decimal ChargePending);

public class BalanceResponse
{
    public List<CurrencyBalance> Balances { get; set; } = [];

    public DateTimeOffset? SettlementRequestedAt { get; set; }

    // a charge not paid in time: the agency cannot sell until it pays it
    public bool Overdue { get; set; }

    public PayoutAccountResponse? PayoutAccount { get; set; }

    public CommissionRatesResponse Rates { get; set; } = null!;
}

public class SettlementResponse
{
    public Guid Id { get; set; }
    public Guid AgencyId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTimeOffset Until { get; set; }
    public DateTimeOffset? DueAt { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
    public string? TransferReference { get; set; }
    public string? PayoutAccountNumber { get; set; }
    // a payout without a verified payout account: it cannot be paid until the agency sets one
    public bool MissingPayoutAccount { get; set; }
}

// POST /Agency/me/settlements/{id}/payment: the client pays the charge with Stripe.js
// paid: a saved method was charged at once
public record SettlementChargeResponse(string? ClientSecret, decimal Amount, string Currency, bool Paid);
