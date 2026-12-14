using TravelAgency.DataBase;
using TravelAgency.Domain;
using TravelAgency.Domain.Users;
using TravelAgency.Logic;

namespace TravelAgency.Seed.Seeders.Users;

public class TouristSeeder : SeederBase<Tourist>
{
    public TouristSeeder() : base("Users/tourist")
    {
    }

    protected override async Task ConfigureSeed(TravelAgencyContext dbContext)
    {
        foreach (var item in Data)
        {
            item.Password = SecurityService.EncryptPassword(item.Password);
        }

        await SingleData(dbContext);
    }
}