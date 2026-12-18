using TravelAgency.Domain;

namespace TravelAgency.Logic.Request;

public class CityRequest
{
    public string Name { get; set; } = null!;

    // ISO 3166-1 alpha-2
    public string CountryCode { get; set; } = null!;

    public Guid ImageId { get; set; }

    public City City(City? city = null)
    {
        city ??= new City(Name, CountryCode, ImageId);
        city.Name = Name;
        city.CountryCode = CountryCode;
        city.ImageId = ImageId;

        return city;
    }
}