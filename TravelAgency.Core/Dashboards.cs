namespace TravelAgency.Core;

// The state of an agency as the dashboards count it (#12): inactive first, then its review and its fee
public static class AgencyStates
{
    public const string Pending = "Pending";
    public const string Rejected = "Rejected";
    // approved, waiting for its registration fee
    public const string FeePending = "FeePending";
    public const string Active = "Active";
    public const string Inactive = "Inactive";

    public static readonly string[] All = [Pending, FeePending, Active, Inactive, Rejected];
}

// The periods of the series of the dashboards, as date_trunc of PostgreSQL names them
public static class DashboardIntervals
{
    public const string Day = "day";
    public const string Week = "week";
    public const string Month = "month";

    public static readonly string[] All = [Day, Week, Month];
}

// The formats of the exports of the lists (#35)
public static class ExportFormats
{
    public const string Csv = "csv";
    public const string Xlsx = "xlsx";

    public static readonly string[] All = [Csv, Xlsx];
}
