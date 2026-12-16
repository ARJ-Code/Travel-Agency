namespace TravelAgency.Logic.Response;

// A created reserve. An online one is PendingPayment: the client pays it with Stripe.js (clientSecret)
// before expiresAt and then confirms it (POST /ReserveTourist/{id}/confirm).
public class ReserveResponse
{
    public Guid Id { get; set; }

    // ReserveStatus
    public string Status { get; set; } = "";

    public decimal Amount { get; set; }

    public string Currency { get; set; } = "";

    // the client secret of the PaymentIntent of Stripe (online reserves pending payment)
    public string? ClientSecret { get; set; }

    public DateTimeOffset? ExpiresAt { get; set; }

    // PaymentStatus
    public string PaymentStatus { get; set; } = "";
}
