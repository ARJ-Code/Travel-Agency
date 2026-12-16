namespace TravelAgency.Domain.Payments;

// An event of a payment provider already handled, so a repeated delivery does nothing
public class ProcessedWebhookEvent
{
    public ProcessedWebhookEvent(string id, string type)
    {
        Id = id;
        Type = type;
    }

    // the id of the event in the provider (evt_...)
    public string Id { get; set; }

    public string Type { get; set; }

    public DateTimeOffset ProcessedAt { get; set; } = DateTimeOffset.UtcNow;
}
