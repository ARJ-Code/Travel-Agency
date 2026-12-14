using TravelAgency.DataBase;
using TravelAgency.Domain;

namespace TravelAgency.Seed.Seeders;

public class AgencySeeder : SeederBase<Agency>
{
    public AgencySeeder() : base("agency")
    {
    }

    protected override async Task ConfigureSeed(TravelAgencyContext dbContext) => await SingleData(dbContext);
}