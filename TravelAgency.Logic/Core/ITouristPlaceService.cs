using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Core;

public interface ITouristPlaceService
{
    Task<ApiResponse<IdResponse>> CreateTouristPlace(TouristPlaceRequest touristPlace, UserBasic user);
    Task<ApiResponse> UpdateTouristPlace(Guid id, TouristPlaceRequest touristPlace, UserBasic user);
    Task<ApiResponse> DeleteTouristPlace(Guid id, UserBasic user);
}