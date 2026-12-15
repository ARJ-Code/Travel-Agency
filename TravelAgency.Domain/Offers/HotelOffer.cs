using TravelAgency.Core.Enums;
using TravelAgency.Domain.Packages;
using TravelAgency.Domain.Services;

namespace TravelAgency.Domain.Offers;

public class HotelOffer : Offer
{
    public HotelOffer(string name, int availability, string description, decimal price, DateTimeOffset? startDate,
        DateTimeOffset? endDate, Guid agencyId, Guid hotelId, Guid imageId)
        : base(description, price, name, availability, startDate, endDate, agencyId, imageId, OfferType.Hotel)
    {
        HotelId = hotelId;
    }

    public Guid HotelId { get; set; }

    public Hotel Hotel { get; set; } = null!;
    
    public ICollection<Package> Packages { get; set; } = null!;
}