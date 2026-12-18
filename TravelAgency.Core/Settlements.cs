namespace TravelAgency.Core;

// The commissions of the platform (#16): on online sales, and a lower one on counter sales
public static class CommissionKinds
{
    public const string Online = "Online";
    public const string Counter = "Counter";
}

// A movement of the balance of an agency (LedgerEntry.Type)
public static class LedgerEntryTypes
{
    // an online sale: the platform collected the price, it owes the agency the price minus its commission
    public const string OnlineSale = "OnlineSale";
    // a counter sale: the agency collected the price, it owes the platform its commission
    public const string CounterSale = "CounterSale";
    // a refund of a sale: the opposite movement, for the part refunded
    public const string Refund = "Refund";
}

// Whether an agency has a payout account and it is verified (AdminAgency.PayoutAccount)
public static class PayoutAccountStatus
{
    public const string None = "None";
    public const string Unverified = "Unverified";
    public const string Verified = "Verified";
}

// The state of a settlement (Settlement.Status)
public static class SettlementStatus
{
    // the platform owes the agency: a transfer to its payout account
    public const string PayoutPending = "PayoutPending";
    // the agency owes the platform: it pays it with Stripe in its panel
    public const string ChargePending = "ChargePending";
    public const string Paid = "Paid";
    // nothing to pay (the movements added up to 0)
    public const string Closed = "Closed";
}
