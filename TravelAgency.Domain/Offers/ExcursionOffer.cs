using TravelAgency.Core.Enums;
using TravelAgency.Domain.Packages;
using TravelAgency.Domain.Services;

namespace TravelAgency.Domain.Offers;

public class ExcursionOffer : Offer
{
    public ExcursionOffer(string name, int availability, string description, decimal price, DateTimeOffset? startDate,
        DateTimeOffset? endDate, Guid agencyId, Guid excursionId, Guid imageId)
        : base(description, price, name, availability, startDate, endDate, agencyId, imageId, OfferType.Excursion)
    {
        ExcursionId = excursionId;
    }

    public Guid ExcursionId { get; set; }

    public Excursion Excursion { get; set; } = null!;

    public ICollection<Package> Packages { get; set; } = null!;
}