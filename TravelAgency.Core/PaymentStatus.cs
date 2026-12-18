namespace TravelAgency.Core;

// Who collected a payment (Payment.Provider): Stripe for the online ones, Counter for the ones the agency
// collects itself
public static class PaymentProviders
{
    public const string Stripe = "Stripe";
    public const string Counter = "Counter";
}

// The state of a payment (Payment.Status)
public static class PaymentStatus
{
    // created in Stripe, waiting for the tourist to pay
    public const string Pending = "Pending";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
    // not paid in time, or cancelled before paying
    public const string Cancelled = "Cancelled";
    public const string Refunded = "Refunded";
    public const string PartiallyRefunded = "PartiallyRefunded";
}

// What an online payment pays (metadata "purpose" of the payment in Stripe): the webhook gives each
// event to the handler of its purpose
public static class PaymentPurposes
{
    public const string Reserve = "reserve";
    public const string AgencyFee = "agencyFee";
    public const string Settlement = "settlement";
}

// The state of a reserve (Reserve.Status): an online reserve holds its places while the tourist pays
// (PendingPayment) until it is paid (Confirmed) or its time runs out (Expired); a counter sale is
// Confirmed at once. Cancelled ones gave their places back (#15).
public static class ReserveStatus
{
    public const string PendingPayment = "PendingPayment";
    public const string Confirmed = "Confirmed";
    public const string Cancelled = "Cancelled";
    public const string Expired = "Expired";
}
