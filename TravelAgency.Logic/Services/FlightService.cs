using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Services;

public class FlightService : IFlightService
{
    private readonly TravelAgencyContext _context;

    public FlightService(TravelAgencyContext context)
    {
        _context = context;
    }

    public async Task<ApiResponse<IdResponse>> CreateFlight(FlightRequest flight, UserBasic user)
    {
        if (!Helpers.CheckPermissions(user))
            return new Forbidden<IdResponse>(Messages.NoPermission);

        if (await CheckIfFlightExists(flight))
            return new Conflict<IdResponse>(Messages.FlightExists);

        var isCoherent = await CheckCoherence(flight);
        if (!isCoherent.Ok) return isCoherent.ConvertApiResponse<IdResponse>();

        var entity = flight.Flight();
        _context.Flights.Add(entity);
        await _context.SaveChangesAsync();

        return new ApiResponse<IdResponse>(new IdResponse { Id = entity.Id });
    }

    public async Task<ApiResponse> UpdateFlight(Guid id, FlightRequest flightRequest, UserBasic user)
    {
        if (!Helpers.CheckPermissions(user))
            return new Forbidden(Messages.NoPermission);

        var flight = await _context.Flights.FindAsync(id);
        if (flight is null)
            return new NotFound(Messages.FlightNotFound);

        if (await CheckIfFlightExists(flightRequest))
            return new Conflict(Messages.FlightExists);

        var isCoherent = await CheckCoherence(flightRequest);
        if (!isCoherent.Ok) return isCoherent;

        var inUse = await CheckDependency(id);
        if (!inUse.Ok) return inUse;

        var newFlight = flightRequest.Flight(flight);
        newFlight.Id = id;

        _context.Update(newFlight);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    public async Task<ApiResponse> DeleteFlight(Guid id, UserBasic user)
    {
        if (!Helpers.CheckPermissions(user))
            return new Forbidden(Messages.NoPermission);

        var inUse = await CheckDependency(id);
        if (!inUse.Ok) return inUse;

        var flight = await _context.Flights.FindAsync(id);

        if (flight is null)
            return new NotFound(Messages.FlightNotFound);

        _context.Flights.Remove(flight);
        await _context.SaveChangesAsync();
        return new ApiResponse();
    }

    private async Task<ApiResponse> CheckDependency(Guid id)
    {
        if (await _context.FlightOffers.AnyAsync(o => o.FlightId == id))
            return new BadRequest(Messages.FlightHasOffer);

        return new ApiResponse();
    }

    private async Task<ApiResponse> CheckCoherence(FlightRequest flight)
    {
        if (flight.OriginId == flight.DestinationId)
            return new BadRequest(Messages.SameOriginAndDestination);
        var origin = await _context.Cities.FindAsync(flight.OriginId);
        if (origin is null)
            return new NotFound(Messages.OriginNotFound);
        var destination = await _context.Cities.FindAsync(flight.DestinationId);
        if (destination is null)
            return new NotFound(Messages.DestinationNotFound);
        if (flight.Duration <= 0)
            return new BadRequest(Messages.NegativeDuration);

        return new ApiResponse();
    }

    private async Task<bool> CheckIfFlightExists(FlightRequest flight, Guid? id = null)
    {
        return await _context.Flights.AnyAsync(f =>
            f.Company == flight.Company &&
            f.OriginId == flight.OriginId &&
            f.DestinationId == flight.DestinationId && id != null && id == f.Id
        );
    }
}