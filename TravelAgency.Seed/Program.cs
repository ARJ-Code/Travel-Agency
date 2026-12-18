using Microsoft.EntityFrameworkCore;
using TravelAgency.DataBase;
using TravelAgency.Seed.Seeders;
using TravelAgency.Seed.Seeders.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using TravelAgency.Seed.Seeders.Users;
using TravelAgency.Seed.Demo;

// --demo (or Seed__Demo=true) also loads the demo data: a year of agencies, offers, sales and settlements
var demo = args.Contains("--demo") ||
           string.Equals(Environment.GetEnvironmentVariable("Seed__Demo"), "true", StringComparison.OrdinalIgnoreCase);


var serviceCollection = new ServiceCollection();
serviceCollection.AddLogging(builder => { builder.AddConsole(); });


// the same variable as the API; by default, the local database of docker-compose.yml
var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
                       ?? "Host=localhost;Port=5432;Database=travel_agency;Username=travel_agency;Password=travel_agency";

var optionsBuilder = new DbContextOptionsBuilder<TravelAgencyContext>();
optionsBuilder.UseNpgsql(connectionString);

var serviceProvider = serviceCollection.BuildServiceProvider();
var logger = serviceProvider.GetRequiredService<ILogger<Program>>();

await using (var context = new TravelAgencyContext(optionsBuilder.Options))
{
    try
    {
        logger.LogInformation("Migrate the database...");
        context.Database.Migrate();

        logger.LogInformation("Seeding the database...");
        await SeedDatabase(context);

        if (demo)
        {
            logger.LogInformation("Seeding the demo data...");
            await new DemoSeeder(context, logger).Execute();
        }
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "An error occurred while seeding the database");
        Environment.ExitCode = 1;
    }
}


static async Task SeedDatabase(TravelAgencyContext context)
{
    // Create Seeders
    var image = new ImageSeeder();
    var agency = new AgencySeeder();

    var tourist = new TouristSeeder();
    var userAgency = new UsersAgencySeeder();

    var city = new CitySeeder();
    var touristPlace = new TouristPlaceSeeder();
    var touristActivity = new TouristActivitySeeder();
    var hotel = new HotelSeeder();
    var excursion = new ExcursionSeeder();
    var flight = new FlightSeeder();
    var facility = new FacilitySeeder();

    // Execute
    await image.Execute(context);
    await agency.Execute(context);

    await tourist.Execute(context);
    await userAgency.Execute(context);

    await city.Execute(context);
    await touristPlace.Execute(context);
    await touristActivity.Execute(context);
    await hotel.Execute(context);
    await flight.Execute(context);
    await excursion.Execute(context);
    await facility.Execute(context);
}