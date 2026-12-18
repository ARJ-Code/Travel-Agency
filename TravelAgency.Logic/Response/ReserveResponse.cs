namespace TravelAgency.Logic.Response;

// POST /Checkout: the reserves of the cart, paid together with one payment (confirm or resume it with
// any of them: POST /ReserveTourist/{id}/confirm, GET /ReserveTourist/{id}/payment)
public class CheckoutResponse
{
    public List<Guid> ReserveIds { get; set; } = [];
    public string Status { get; set; } = "";
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "";
    public string? ClientSecret { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public string PaymentStatus { get; set; } = "";
}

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
