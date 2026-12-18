using Microsoft.EntityFrameworkCore;
using TravelAgency.DataBase;
using TravelAgency.Domain.Services;

namespace TravelAgency.Seed.Seeders.Services;

public class TouristPlaceSeeder : SeederBase<TouristPlace>
{
    public TouristPlaceSeeder() : base("Services/touristPlace")
    {
    }

    protected override async Task ConfigureSeed(TravelAgencyContext dbContext)
    {
        foreach (var item in Data)
        {
            var image = await dbContext.Images.Where(x => x.Name == item.Image.Name).SingleOrDefaultAsync();
            if (image is null)
                throw new Exception($"Image with name {item.Image.Name} not found");

            var city = await dbContext.Cities.Where(x => x.Name == item.City.Name && x.CountryCode == item.City.CountryCode)
                .SingleOrDefaultAsync();
            if (city is null)
                throw new Exception($"City with name {item.City.Name} and country {item.City.CountryCode} not found");

            item.Image = image;
            item.City = city;
        }

        await SingleData(dbContext);
    }
}