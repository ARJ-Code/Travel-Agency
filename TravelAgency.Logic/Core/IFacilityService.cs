using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Core;

public interface IFacilityService
{
    Task<ApiResponse<IdResponse>> CreateFacility(FacilityRequest flight, UserBasic user);
    Task<ApiResponse> UpdateFacility(Guid id, FacilityRequest flight, UserBasic user);
    Task<ApiResponse> DeleteFacility(Guid id, UserBasic user);
}