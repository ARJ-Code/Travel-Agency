using TravelAgency.Core.Enums;
using TravelAgency.Domain.Packages;
using TravelAgency.Domain.Services;

namespace TravelAgency.Domain.Offers;

public class FlightOffer : Offer
{
    public FlightOffer(string name, int availability, string description, decimal price, DateTimeOffset? startDate,
        DateTimeOffset? endDate, Guid agencyId, Guid flightId, Guid imageId)
        : base(description, price, name, availability, startDate, endDate, agencyId, imageId, OfferType.Flight)
    {
        FlightId = flightId;
    }

    public Guid FlightId { get; set; }

    public Flight Flight { get; set; } = null!;
    public ICollection<Package> Packages { get; set; } = null!;
}