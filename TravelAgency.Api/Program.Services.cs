using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using TravelAgency.Api.Core;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.OData;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OData.Edm;
using Microsoft.OData.ModelBuilder;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.DataBase.Core;
using TravelAgency.DataBase.Queries;
using TravelAgency.DataBase.Queries.Reserves;
using TravelAgency.DataBase.Queries.Users;
using TravelAgency.Domain;
using TravelAgency.Domain.Images;
using TravelAgency.Domain.Offers;
using TravelAgency.Domain.Packages;
using TravelAgency.Domain.Payments;
using TravelAgency.Domain.Reactions;
using TravelAgency.Domain.Services;
using TravelAgency.Domain.Users;
using TravelAgency.Logic;
using TravelAgency.Logic.Auth;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Images;
using TravelAgency.Logic.Offers;
using TravelAgency.Logic.Packages;
using TravelAgency.Logic.Reactions;
using TravelAgency.Logic.Reserves;
using TravelAgency.Logic.Services;

namespace TravelAgency.Api;

public static class ProgramServices
{
    public static void AddAllServices(this IServiceCollection services)
    {
        // Configure queries
        services.AddScoped<IQueryEntity<UserAgency>, UserAgencyQuery>();
        services.AddScoped<IQueryEntity<User>, UserAppQuery>();

        services.AddScoped<IQueryEntity<Flight>, PublicQuery<Flight>>();
        services.AddScoped<IQueryEntity<Excursion>, PublicQuery<Excursion>>();
        services.AddScoped<IQueryEntity<Hotel>, PublicQuery<Hotel>>();
        services.AddScoped<IQueryEntity<TouristActivity>, PublicQuery<TouristActivity>>();
        services.AddScoped<IQueryEntity<Facility>, PublicQuery<Facility>>();
        services.AddScoped<IQueryEntity<TouristPlace>, PublicQuery<TouristPlace>>();
        services.AddScoped<IQueryEntity<City>, PublicQuery<City>>();

        services.AddScoped<IQueryEntity<ExcursionOffer>, PublicQuery<ExcursionOffer>>();
        services.AddScoped<IQueryEntity<HotelOffer>, PublicQuery<HotelOffer>>();
        services.AddScoped<IQueryEntity<FlightOffer>, PublicQuery<FlightOffer>>();

        services.AddScoped<IQueryEntity<Package>, PublicQuery<Package>>();

        services.AddScoped<IQueryEntity<ReserveTicket>, ReserveQuery<ReserveTicket>>();
        services.AddScoped<IQueryEntity<ReserveTourist>, ReserveQuery<ReserveTourist>>();

        services.AddScoped<IQueryEntity<Reaction>, PublicQuery<Reaction>>();

        // Configure commands
        services.AddScoped<IAuthenticationService, AuthenticationService>();

        services.AddScoped<IExcursionService, ExcursionService>();
        services.AddScoped<IHotelService, HotelService>();
        services.AddScoped<ITouristPlaceService, TouristPlaceService>();
        services.AddScoped<IFlightService, FlightService>();
        services.AddScoped<ITouristActivityService, TouristActivityService>();
        services.AddScoped<IFacilityService, FacilityService>();
        services.AddScoped<ICityService, CityService>();

        services.AddScoped<IOfferService<HotelOffer>, OfferService<HotelOffer>>();
        services.AddScoped<IOfferService<ExcursionOffer>, OfferService<ExcursionOffer>>();
        services.AddScoped<IOfferService<FlightOffer>, OfferService<FlightOffer>>();

        services.AddScoped<IPackageService, PackageService>();

        services.AddScoped<IReserveService<ReserveTicket, PaymentTicket>, ReserveTicketService>();
        services.AddScoped<IReserveService<ReserveTourist, PaymentOnline>, ReserveTouristService>();

        services.AddScoped<IImageService, ImageService>();
        services.AddScoped<IReactionService, ReactionService>();

        services.AddScoped<SecurityService>();
    }

    public static void AddDataBase(this IServiceCollection services, IConfiguration configuration)
    {
        // Obtener la cadena de conexión desde la configuración
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        // Configurar el contexto de la base de datos para usar PostgreSQL
        services.AddDbContext<TravelAgencyContext>(options =>
            options.UseNpgsql(connectionString));
    }

    public static void AddMyAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // keep the claims of SecurityService.JwtAuth (id, name, role) with their own names
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    NameClaimType = MyClaims.Name,
                    RoleClaimType = MyClaims.Role,
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = configuration["Jwt:Issuer"],
                    ValidAudience = configuration["Jwt:Audience"],
                    IssuerSigningKey =
                        new SymmetricSecurityKey(
                            Encoding.UTF8.GetBytes(configuration["Jwt:Key"]!))
                };
            });
    }

    public const string AuthRateLimit = "auth";

    // Login and registration accept RateLimiting:Auth:PermitLimit requests (10 by default) per
    // RateLimiting:Auth:WindowSeconds (60) from each IP address, against password guessing and
    // mass registration; over it they answer 429.
    public static void AddAuthRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var permitLimit = configuration.GetValue("RateLimiting:Auth:PermitLimit", 10);
        var window = TimeSpan.FromSeconds(configuration.GetValue("RateLimiting:Auth:WindowSeconds", 60));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AuthRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = window }));
        });
    }

    public static void ConfigureOdata(this IServiceCollection services)
    {
        services.AddControllers().AddOData(opt =>
            opt.Select().Count().Filter().Expand().OrderBy().SetMaxTop(TravelAgencyController.MaxPageSize)
                .AddRouteComponents("odata", GetEdmModel()));
    }

    public static void ConfigurePolicies(this IServiceCollection service)
    {
        service.AddAuthorization(options =>
            options.AddPolicy(Policies.App, policy => policy.RequireRole(Roles.AdminApp, Roles.EmployeeApp)));
        service.AddAuthorization(options =>
            options.AddPolicy(Policies.Agency,
                policy => policy.RequireRole(Roles.AdminAgency, Roles.ManagerAgency, Roles.EmployeeAgency)));
        service.AddAuthorization(options =>
            options.AddPolicy(Policies.AgencyManager,
                policy => policy.RequireRole(Roles.AdminAgency, Roles.ManagerAgency)));
        service.AddAuthorization(options =>
            options.AddPolicy(Policies.AgencyEmployee,
                policy => policy.RequireRole(Roles.AdminAgency, Roles.ManagerAgency, Roles.EmployeeAgency)));
        service.AddAuthorization(options =>
            options.AddPolicy(Policies.ReserveTouristAgency,
                policy => policy.RequireRole(Roles.AdminAgency, Roles.ManagerAgency, Roles.EmployeeAgency, Roles.Tourist)));
    }

    private static IEdmModel GetEdmModel()
    {
        var builder = new ODataConventionModelBuilder();

        // Configure entities
        builder.EntitySet<UserAgency>("UserAgency");
        builder.EntitySet<User>("UserApp");

        builder.EntitySet<Flight>("Flight");
        builder.EntitySet<Excursion>("Excursion");
        builder.EntitySet<Hotel>("Hotel");
        builder.EntitySet<TouristPlace>("TouristPlace");
        builder.EntitySet<TouristActivity>("TouristActivity");
        builder.EntitySet<Facility>("Facility");
        builder.EntitySet<City>("City");

        builder.EntitySet<HotelOffer>("HotelOffer");
        builder.EntitySet<ExcursionOffer>("ExcursionOffer");
        builder.EntitySet<FlightOffer>("FlightOffer");

        builder.EntitySet<Package>("Package");

        builder.EntitySet<ReserveTicket>("ReserveTicket");
        builder.EntitySet<ReserveTourist>("ReserveTourist");

        builder.EntitySet<Image>("Image");
        builder.EntitySet<Reaction>("Reaction");

        return builder.GetEdmModel();
    }
}