namespace TravelAgency.Logic.Request;

public record RepublishOfferRequest(DateTimeOffset StartDate, DateTimeOffset EndDate, int? Availability, decimal? Price);

public record RepublishPackageRequest(DateTimeOffset StartDate, Dictionary<Guid, int>? Availabilities);
