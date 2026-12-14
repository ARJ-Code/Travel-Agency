using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Core;

public interface ITouristActivityService
{
    Task<ApiResponse<IdResponse>> CreateTouristActivity(TouristActivityRequest touristActivity, UserBasic user);
    Task<ApiResponse> UpdateTouristActivity(Guid id, TouristActivityRequest touristActivity, UserBasic user);
    Task<ApiResponse> DeleteTouristActivity(Guid id, UserBasic user);
}