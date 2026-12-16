namespace TravelAgency.Logic.Payments;

// The section Stripe of the configuration (user secrets or Stripe__SecretKey... in deployments). The API
// starts without it: only a payment fails when it is missing.
public class StripeOptions
{
    public const string Section = "Stripe";

    // sk_test_... in development
    public string SecretKey { get; set; } = "";

    // pk_test_..., the client uses it (it is public)
    public string PublishableKey { get; set; } = "";

    // whsec_..., to verify the signature of the webhooks
    public string WebhookSecret { get; set; } = "";

    // how old (seconds) a signed webhook can be
    public int WebhookTolerance { get; set; } = 300;

    public string ApiBase { get; set; } = "https://api.stripe.com/";
}
