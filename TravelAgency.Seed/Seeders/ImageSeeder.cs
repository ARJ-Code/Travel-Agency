using TravelAgency.DataBase;
using TravelAgency.Domain.Images;

namespace TravelAgency.Seed.Seeders;

public class ImageSeeder : SeederBase<Image>
{
    public ImageSeeder() : base("image")
    {
    }

    protected override async Task ConfigureSeed(TravelAgencyContext dbContext) => await SingleData(dbContext);
}