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

    public TimeZoneInfo TimeZoneInfo() => System.TimeZoneInfo.FindSystemTimeZoneById(TimeZone);
}
