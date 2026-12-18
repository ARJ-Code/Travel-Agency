using TravelAgency.Core;
using TravelAgency.Domain.Images;
using TravelAgency.Domain.Services;

namespace TravelAgency.Domain;

public class City : Entity, IActivatable
{
    public string Name { get; set; }

    // ISO 3166-1 alpha-2
    public string CountryCode { get; set; }

    public Country Country { get; set; } = null!;

    public City(string name, string countryCode, Guid imageId)
    {
        this.Name = name;
        this.CountryCode = countryCode;
        this.ImageId = imageId;
    }

    public Guid ImageId { get; set; }

    public Image Image { get; set; } = null!;

    public ICollection<TouristPlace> TouristPlaces { get; set; } = null!;

    public ICollection<Flight> OriginFlights { get; set; } = null!;

    public ICollection<Flight> DestinationFlights { get; set; } = null!;

    public bool IsActive { get; set; } = true;
}