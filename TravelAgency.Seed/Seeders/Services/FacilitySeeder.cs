using TravelAgency.DataBase;
using TravelAgency.Domain.Services;

namespace TravelAgency.Seed.Seeders.Services;

public class FacilitySeeder : SeederBase<Facility>
{
    public FacilitySeeder() : base("Services/facility")
    {
    }

    protected override async Task ConfigureSeed(TravelAgencyContext dbContext) => await SingleData(dbContext);
}