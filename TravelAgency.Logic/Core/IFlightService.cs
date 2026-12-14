using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Core;

public interface IFlightService
{
    Task<ApiResponse<IdResponse>> CreateFlight(FlightRequest flight, UserBasic user);
    Task<ApiResponse> UpdateFlight(Guid id, FlightRequest flight, UserBasic user);
    Task<ApiResponse> DeleteFlight(Guid id, UserBasic user);
}