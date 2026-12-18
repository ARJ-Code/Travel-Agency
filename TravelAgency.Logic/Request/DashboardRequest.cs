using TravelAgency.Core;

namespace TravelAgency.Logic.Request;

// The period of a dashboard (#11, #12), bound from the query string: from (inclusive) to (exclusive),
// the last 30 days by default
public class DashboardRequest
{
    public const int DefaultDays = 30;
    public const int MaxTop = 50;
    public static readonly string[] Orders = ["revenue", "reserves"];

    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }

    // DashboardIntervals: the periods of the series
    public string Interval { get; set; } = DashboardIntervals.Day;

    // how many elements the rankings have, and what they are ordered by
    public int Top { get; set; } = 10;
    public string OrderBy { get; set; } = "revenue";

    // the agency of the agency dashboard read by a user of the app
    public Guid? AgencyId { get; set; }

    // the most days of a period: about a year of days, or three years of weeks or months
    public int MaxDays => Interval == DashboardIntervals.Day ? 400 : 1100;

    public (DateTimeOffset From, DateTimeOffset To) Period(DateTimeOffset now)
    {
        var to = (To ?? now).ToUniversalTime();
        var from = (From ?? to.AddDays(-DefaultDays)).ToUniversalTime();
        return (from, to);
    }
}

// The format of an export (#35), bound from the query string next to the OData query of the list
public class ExportRequest
{
    public static readonly string[] Delimiters = [",", ";"];

    // ExportFormats
    public string Format { get; set; } = ExportFormats.Csv;

    // the separator of the fields of a CSV
    public string Delimiter { get; set; } = ",";
}
