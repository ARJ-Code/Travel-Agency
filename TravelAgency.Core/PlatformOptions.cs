namespace TravelAgency.Core;

// the section Platform of the configuration
public class PlatformOptions
{
    public const string Section = "Platform";

    // ISO 4217 code of the amounts of the platform (offers, packages, payments)
    public string Currency { get; set; } = "USD";

    // IANA id (America/Havana) of the time zone of the platform: where a day starts and ends when
    // dates are grouped by day, week or month. Dates are stored and sent in UTC.
    public string TimeZone { get; set; } = "UTC";

    // how long an online reserve holds its places while the tourist pays
    public int ReserveHoldMinutes { get; set; } = 15;

    // the cancellation policy of the agencies without their own (#15); empty: CancellationPolicy.Default
    public List<CancellationTier> CancellationPolicy { get; set; } = [];

    // the commissions (percent) until the admin of the app sets them (#16)
    public decimal OnlineCommissionRate { get; set; } = 10;

    public decimal CounterCommissionRate { get; set; } = 3;

    // the days an agency has to pay a settlement it owes before it cannot sell
    public int SettlementDueDays { get; set; } = 15;

    public List<CancellationTier> DefaultCancellationPolicy() =>
        CancellationPolicy.Count > 0 ? CancellationPolicy : Core.CancellationPolicy.Default();

    public TimeZoneInfo TimeZoneInfo() => System.TimeZoneInfo.FindSystemTimeZoneById(TimeZone);
}
