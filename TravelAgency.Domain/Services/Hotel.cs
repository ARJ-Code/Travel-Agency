using TravelAgency.Core;
using TravelAgency.Core.Enums;
using TravelAgency.Domain.Images;
using TravelAgency.Domain.Offers;

namespace TravelAgency.Domain.Services;

public class Hotel : Entity, IActivatable
{
    public Hotel(string name, HotelCategory category, Guid touristPlaceId, Guid imageId)
    {
        Name = name;
        Category = category;
        TouristPlaceId = touristPlaceId;
        ImageId = imageId;
    }

    public string Name { get; set; }

    public HotelCategory Category { get; set; }

    public Guid TouristPlaceId { get; set; }

    public TouristPlace TouristPlace { get; set; } = null!;

    public Image Image { get; set; } = null!;

    public Guid ImageId { get; set; }

    public ICollection<HotelOffer> Offers { get; set; } = null!;

    public ICollection<Excursion> OverNightExcursions { get; set; } = null!;

    public bool IsActive { get; set; } = true;
}