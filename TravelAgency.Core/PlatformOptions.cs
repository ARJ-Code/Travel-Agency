namespace TravelAgency.Core;

// the section Platform of the configuration
public class PlatformOptions
{
    public const string Section = "Platform";

    // ISO 4217 code of the amounts of the platform (offers, packages, payments)
    public string Currency { get; set; } = "USD";
}
