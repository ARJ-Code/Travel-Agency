namespace TravelAgency.Core;

// A step of a cancellation policy: cancelling at least DaysBefore days before the start of the trip gives
// back RefundPercent of the price
public class CancellationTier
{
    public int DaysBefore { get; set; }

    public decimal RefundPercent { get; set; }
}

public static class CancellationPolicy
{
    // the platform default: everything until 7 days before, half until 2 days, nothing after
    public static List<CancellationTier> Default() =>
    [
        new() { DaysBefore = 7, RefundPercent = 100 },
        new() { DaysBefore = 2, RefundPercent = 50 }
    ];

    // the percent of the price given back when cancelling at now a trip that starts at start: the step with
    // the most days that is still in time, or 0 (and 0 once the trip started)
    public static decimal RefundPercent(IEnumerable<CancellationTier> tiers, DateTimeOffset start, DateTimeOffset now)
    {
        if (now >= start) return 0;

        return tiers.OrderByDescending(t => t.DaysBefore)
            .FirstOrDefault(t => now <= start.AddDays(-t.DaysBefore))?.RefundPercent ?? 0;
    }
}
