using TravelAgency.Core;

namespace TravelAgency.Domain;

// A commission of the platform (CommissionKinds) from a moment on: the newest of each kind applies, the
// older ones are its history. Each movement keeps the rate it was charged with.
public class CommissionRate : Entity
{
    public CommissionRate(string kind, decimal rate)
    {
        Kind = kind;
        Rate = rate;
    }

    public string Kind { get; set; }

    // percent of the price
    public decimal Rate { get; set; }

    public DateTimeOffset From { get; set; } = DateTimeOffset.UtcNow;

    public Guid? UserId { get; set; }
}

// A movement of the balance of an agency with the platform. Net is what it adds to what the platform owes
// the agency (negative: what the agency owes). Settled when it belongs to a settlement.
public class LedgerEntry : Entity
{
    public LedgerEntry(Guid agencyId, string type, decimal amount, decimal commissionRate, decimal commission,
        decimal net, string currency)
    {
        AgencyId = agencyId;
        Type = type;
        Amount = amount;
        CommissionRate = commissionRate;
        Commission = commission;
        Net = net;
        Currency = currency;
    }

    public Guid AgencyId { get; set; }

    // LedgerEntryTypes
    public string Type { get; set; }

    // the reserve sold or refunded
    public Guid? ReserveId { get; set; }

    // OnlineSale or CounterSale: the sale of a refund
    public string? SaleType { get; set; }

    // the price of the sale, or the amount refunded
    public decimal Amount { get; set; }

    public decimal CommissionRate { get; set; }

    // the commission of the platform (given back, negative, on refunds)
    public decimal Commission { get; set; }

    public decimal Net { get; set; }

    public string Currency { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Guid? SettlementId { get; set; }
}

// The settlement of the movements of an agency until a moment, in one currency: the platform pays the
// agency (a transfer) or the agency pays the platform (with Stripe)
public class Settlement : Entity
{
    public Settlement(Guid agencyId, decimal amount, string currency, DateTimeOffset until)
    {
        AgencyId = agencyId;
        Amount = amount;
        Currency = currency;
        Until = until;
    }

    public Guid AgencyId { get; set; }

    public Agency Agency { get; set; } = null!;

    // positive: the platform pays it; negative: the agency pays it
    public decimal Amount { get; set; }

    public string Currency { get; set; }

    // the movements until this moment (UTC)
    public DateTimeOffset Until { get; set; }

    // SettlementStatus
    public string Status { get; set; } = SettlementStatus.Closed;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    // the user of the app who settled it (null: the monthly settlement)
    public Guid? CreatedById { get; set; }

    // a charge: until when the agency can pay it and still sell
    public DateTimeOffset? DueAt { get; set; }

    public DateTimeOffset? PaidAt { get; set; }

    // a payout: the reference of the bank transfer and who recorded it
    public string? TransferReference { get; set; }

    public Guid? PaidById { get; set; }

    // a charge: the PaymentIntent of Stripe, and whether to save its method for the next charges
    public string? ProviderPaymentId { get; set; }

    public bool SavePaymentMethod { get; set; }

    // the payout account of the agency when it was settled (verified accounts only)
    public string? PayoutHolder { get; set; }

    public string? PayoutBank { get; set; }

    public string? PayoutAccountNumber { get; set; }
}

// Where the platform pays an agency: set by its admin (with their password), verified by the admin of the
// app when the holder is not the legal name of the agency. Only the agency and the app see it.
public class AgencyPayoutAccount
{
    public AgencyPayoutAccount(Guid agencyId, string holder, string bank, string accountNumber, string currency)
    {
        AgencyId = agencyId;
        Holder = holder;
        Bank = bank;
        AccountNumber = accountNumber;
        Currency = currency;
    }

    public Guid AgencyId { get; set; }

    public string Holder { get; set; }

    public string Bank { get; set; }

    // number, CLABE or IBAN
    public string AccountNumber { get; set; }

    public string Currency { get; set; }

    public bool Verified { get; set; }

    public Guid? VerifiedById { get; set; }

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
