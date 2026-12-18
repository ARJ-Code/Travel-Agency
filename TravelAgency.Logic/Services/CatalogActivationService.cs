using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain;
using TravelAgency.Domain.Services;
using TravelAgency.Logic.Core;

namespace TravelAgency.Logic.Services;

public class CatalogActivationService<T> : ICatalogActivationService<T> where T : Entity, IActivatable
{
    private readonly TravelAgencyContext _context;

    private readonly IAuditLog _audit;

    private readonly ILogger<CatalogActivationService<T>> _logger;

    public CatalogActivationService(TravelAgencyContext context, IAuditLog audit,
        ILogger<CatalogActivationService<T>> logger)
    {
        _context = context;
        _audit = audit;
        _logger = logger;
    }

    public async Task<ApiResponse> SetActive(Guid id, bool isActive, UserBasic user)
    {
        if (!Helpers.CheckPermissions(user))
            return new Forbidden(Messages.NoPermission);

        var entity = await _context.Set<T>().FindAsync(id);
        if (entity is null) return new NotFound(NotFoundMessage());

        if (entity.IsActive == isActive) return new ApiResponse();

        entity.IsActive = isActive;
        _audit.Record(user, AuditActions.Activation(typeof(T).Name, isActive), typeof(T).Name, id,
            before: new { IsActive = !isActive }, after: new { IsActive = isActive });
        await _context.SaveChangesAsync();

        _logger.LogInformation("{Type} {Id} {State} by user {UserId}", typeof(T).Name, id,
            isActive ? "activated" : "deactivated", user.Id);

        return new ApiResponse();
    }

    private static string NotFoundMessage() => typeof(T).Name switch
    {
        nameof(City) => Messages.CityNotFound,
        nameof(TouristPlace) => Messages.TouristPlaceNotFound,
        nameof(TouristActivity) => Messages.TouristActivityNotFound,
        nameof(Hotel) => Messages.HotelNotFound,
        nameof(Flight) => Messages.FlightNotFound,
        nameof(Excursion) => Messages.ExcursionNotFound,
        nameof(Facility) => Messages.FacilityNotFound,
        _ => Messages.ElementNotFound
    };
}
