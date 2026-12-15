using TravelAgency.Core;
using TravelAgency.Domain.Images;
using TravelAgency.Domain.Services;

namespace TravelAgency.Domain;

public class City : Entity, IActivatable
{
    public string Name { get; set; }

    public string Country { get; set; }

    public City(string name, string country, Guid imageId)
    {
        this.Name = name;
        this.Country = country;
        this.ImageId = imageId;
    }

    public Guid ImageId { get; set; }

    public Image Image { get; set; } = null!;

    public ICollection<TouristPlace> TouristPlaces { get; set; } = null!;

    public ICollection<Flight> OriginFlights { get; set; } = null!;

    public ICollection<Flight> DestinationFlights { get; set; } = null!;

    public bool IsActive { get; set; } = true;
}