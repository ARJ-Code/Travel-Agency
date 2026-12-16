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
