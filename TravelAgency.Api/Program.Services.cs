using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using TravelAgency.Api.Core;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.OData;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.DataBase.Core;
using TravelAgency.DataBase.Queries;
using TravelAgency.DataBase.Queries.Admin;
using TravelAgency.DataBase.Queries.Agencies;
using TravelAgency.DataBase.Queries.Audit;
using TravelAgency.DataBase.Queries.Offers;
using TravelAgency.DataBase.Queries.Packages;
using TravelAgency.DataBase.Queries.Reserves;
using TravelAgency.DataBase.Queries.Users;
using TravelAgency.Domain;
using TravelAgency.Domain.Audit;
using TravelAgency.Domain.Images;
using TravelAgency.Domain.Offers;
using TravelAgency.Domain.Packages;
using TravelAgency.Domain.Payments;
using TravelAgency.Domain.Reactions;
using TravelAgency.Domain.Services;
using TravelAgency.Domain.Users;
using TravelAgency.Logic;
using TravelAgency.Logic.Agencies;
using TravelAgency.Logic.Audit;
using TravelAgency.Logic.Auth;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Images;
using TravelAgency.Logic.Offers;
using TravelAgency.Logic.Packages;
using TravelAgency.Logic.Payments;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TravelAgency.Logic.Reactions;
using TravelAgency.Logic.Reserves;
using TravelAgency.Logic.Tourists;
using TravelAgency.Logic.Services;
using TravelAgency.Logic.Settlements;

namespace TravelAgency.Api;

public static class ProgramServices
{
    public static void AddAllServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<PlatformOptions>().Bind(configuration.GetSection(PlatformOptions.Section))
            .Validate(o => TimeZoneInfo.TryFindSystemTimeZoneById(o.TimeZone, out _), "Platform:TimeZone is not a time zone")
            .ValidateOnStart();

        // Configure queries
        services.AddScoped<IQueryEntity<UserAgency>, UserAgencyQuery>();
        services.AddScoped<IQueryEntity<User>, UserAppQuery>();
        services.AddScoped<IQueryEntity<Traveler>, TravelerQuery>();

        services.AddScoped<IQueryEntity<Flight>, CatalogQuery<Flight>>();
        services.AddScoped<IQueryEntity<Excursion>, CatalogQuery<Excursion>>();
        services.AddScoped<IQueryEntity<Hotel>, CatalogQuery<Hotel>>();
        services.AddScoped<IQueryEntity<TouristActivity>, CatalogQuery<TouristActivity>>();
        services.AddScoped<IQueryEntity<Facility>, CatalogQuery<Facility>>();
        services.AddScoped<IQueryEntity<TouristPlace>, CatalogQuery<TouristPlace>>();
        services.AddScoped<IQueryEntity<City>, CatalogQuery<City>>();
        services.AddScoped<IQueryEntity<Country>, PublicQuery<Country>>();

        services.AddScoped<IQueryEntity<ExcursionOffer>, ExcursionOfferQuery>();
        services.AddScoped<IQueryEntity<HotelOffer>, HotelOfferQuery>();
        services.AddScoped<IQueryEntity<FlightOffer>, FlightOfferQuery>();

        services.AddScoped<IQueryEntity<Package>, PackageQuery>();

        services.AddScoped<IQueryEntity<ReserveTicket>, ReserveQuery<ReserveTicket>>();
        services.AddScoped<IQueryEntity<ReserveTourist>, ReserveQuery<ReserveTourist>>();

        services.AddScoped<IQueryEntity<Reaction>, PublicQuery<Reaction>>();

        services.AddScoped<IQueryEntity<AuditEntry>, AuditQuery>();

        services.AddScoped<IQueryEntity<AdminUser>, AdminUserQuery>();
        services.AddScoped<IQueryEntity<AdminAgency>, AdminAgencyQuery>();

        services.AddScoped<IQueryEntity<AgencyDocument>, AgencyDocumentQuery>();
        services.AddScoped<IQueryEntity<AgencyFee>, AgencyFeeQuery>();
        services.AddScoped<IQueryEntity<Settlement>, SettlementQuery>();
        services.AddScoped<IQueryEntity<LedgerEntry>, LedgerEntryQuery>();
        services.AddScoped<IQueryEntity<CommissionRate>, CommissionRateQuery>();

        // Configure commands
        services.AddScoped<IAuthenticationService, AuthenticationService>();
        services.AddScoped<IAccountAdminService, AccountAdminService>();
        services.AddScoped<IAgencyUserService, AgencyUserService>();
        services.AddScoped<ITouristService, TouristService>();
        services.AddScoped<IPaymentMethodService, PaymentMethodService>();
        services.AddScoped<IAgencyService, AgencyService>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddScoped<IDocumentStorage, CloudinaryDocumentStorage>();

        services.AddScoped<IExcursionService, ExcursionService>();
        services.AddScoped<IHotelService, HotelService>();
        services.AddScoped<ITouristPlaceService, TouristPlaceService>();
        services.AddScoped<IFlightService, FlightService>();
        services.AddScoped<ITouristActivityService, TouristActivityService>();
        services.AddScoped<IFacilityService, FacilityService>();
        services.AddScoped<ICityService, CityService>();
        services.AddScoped(typeof(ICatalogActivationService<>), typeof(CatalogActivationService<>));

        services.AddScoped<IOfferService<HotelOffer>, OfferService<HotelOffer>>();
        services.AddScoped<IOfferService<ExcursionOffer>, OfferService<ExcursionOffer>>();
        services.AddScoped<IOfferService<FlightOffer>, OfferService<FlightOffer>>();

        services.AddScoped<IPackageService, PackageService>();

        services.AddScoped<IReserveService<ReserveTicket, PaymentTicket>, ReserveTicketService>();
        services.AddScoped<ReserveTouristService>();
        services.AddScoped<IReserveTouristService>(p => p.GetRequiredService<ReserveTouristService>());
        services.AddScoped<IReserveService<ReserveTourist, PaymentOnline>>(p => p.GetRequiredService<ReserveTouristService>());
        services.AddScoped<IPaymentEventHandler, ReservePaymentHandler>();
        services.AddScoped<AgencyPaymentMethods>();
        services.AddScoped<IAgencyFeePaymentService, AgencyFeePaymentService>();
        services.AddScoped<IPaymentEventHandler, AgencyFeePaymentHandler>();
        services.AddHostedService<ReserveExpiryJob>();
        services.AddScoped<ICancellationService, CancellationService>();
        services.AddScoped<LedgerService>();
        services.AddScoped<ILedger>(p => p.GetRequiredService<LedgerService>());
        services.AddScoped<IReserveCancellationListener>(p => p.GetRequiredService<LedgerService>());
        services.AddScoped<ISettlementService, SettlementService>();
        services.AddScoped<IPaymentEventHandler, SettlementPaymentHandler>();
        services.AddScoped<IPayoutAccountService, PayoutAccountService>();
        services.AddScoped<ICommissionRateService, CommissionRateService>();
        services.AddHostedService<SettlementJob>();
        services.AddSingleton<TravelAgency.Logic.Documents.TicketToken>();
        services.AddScoped<TravelAgency.Logic.Documents.IDocumentService, TravelAgency.Logic.Documents.DocumentService>();

        services.AddScoped<IImageService, ImageService>();
        services.AddScoped<IReactionService, ReactionService>();

        services.AddScoped<IAuditLog, AuditLog>();
        services.AddScoped<TravelAgency.Logic.Exports.IExportLog, TravelAgency.Logic.Exports.ExportLog>();
        services.AddScoped<TravelAgency.Logic.Dashboards.IDashboardService, TravelAgency.Logic.Dashboards.DashboardService>();

        // online payments (Stripe): the gateway, the webhook and the handlers of each purpose
        services.AddOptions<StripeOptions>().Bind(configuration.GetSection(StripeOptions.Section));
        services.AddHttpClient<IPaymentGateway, StripeGateway>(client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddScoped<IPaymentWebhookService, PaymentWebhookService>();
        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<SecurityService>();
        services.AddMemoryCache();
        services.AddScoped<AccountStatus>();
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
                // a valid token of a user (or agency) deactivated since it was issued, or of a session ended by a
                // new email, role or password, stops working: 401
                // with the reason in detail, so the client can close the session and show it
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var user = SecurityService.User(context.Principal!);
                        var status = context.HttpContext.RequestServices.GetRequiredService<AccountStatus>();
                        var disabled = user is null
                            ? null
                            : await status.Disabled(user.Id, SecurityService.SessionVersion(context.Principal!));
                        if (disabled is null) return;

                        context.HttpContext.Items[DisabledAccount] = disabled;
                        context.Fail(disabled);
                    },
                    OnChallenge = async context =>
                    {
                        if (context.HttpContext.Items[DisabledAccount] is not string disabled) return;

                        context.HandleResponse();
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        await context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>()
                            .WriteAsync(new ProblemDetailsContext
                            {
                                HttpContext = context.HttpContext,
                                ProblemDetails = { Status = StatusCodes.Status401Unauthorized, Detail = disabled }
                            });
                    }
                };
            });
    }

    private const string DisabledAccount = "DisabledAccount";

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

    // OData query options ($filter, $select, $expand, $orderby, $top, $skip, $count) on the routes of the
    // controllers; the responses are plain JSON (TravelAgencyController.OdataResponse), not the OData format
    public static void ConfigureOdata(this IServiceCollection services)
    {
        services.AddControllers().AddOData(opt =>
            opt.Select().Count().Filter().Expand().OrderBy().SetMaxTop(TravelAgencyController.MaxCatalogPageSize));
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
}