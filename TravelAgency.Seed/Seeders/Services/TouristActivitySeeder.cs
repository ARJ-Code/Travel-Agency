using Microsoft.EntityFrameworkCore;
using TravelAgency.DataBase;
using TravelAgency.Domain.Services;

namespace TravelAgency.Seed.Seeders.Services;

public class TouristActivitySeeder : SeederBase<TouristActivity>
{
    public TouristActivitySeeder() : base("Services/touristActivity")
    {
    }

    protected override async Task ConfigureSeed(TravelAgencyContext dbContext)
    {
        foreach (var item in Data)
        {
            var image = await dbContext.Images.Where(x => x.Name == item.Image.Name).SingleOrDefaultAsync();
            if (image is null)
                throw new Exception($"Image with name {item.Image.Name} not found");

            item.Image = image;
        }

        await SingleData(dbContext);
    }
}