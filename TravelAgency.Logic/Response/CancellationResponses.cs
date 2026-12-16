using TravelAgency.Core;

namespace TravelAgency.Logic.Response;

// GET /ReserveTourist/{id}/cancellation: what cancelling now gives back
public class CancellationPreviewResponse
{
    public bool CanCancel { get; set; }

    // why it cannot be cancelled
    public string? Reason { get; set; }

    public decimal RefundPercent { get; set; }

    public decimal RefundAmount { get; set; }

    public string Currency { get; set; } = "";

    public DateTimeOffset? StartsAt { get; set; }

    public List<CancellationTier> Policy { get; set; } = [];
}

// a cancelled reserve
public class CancellationResponse
{
    public Guid Id { get; set; }

    public string Status { get; set; } = "";

    public decimal RefundAmount { get; set; }

    public string Currency { get; set; } = "";

    public string PaymentStatus { get; set; } = "";
}
