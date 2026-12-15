using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Core;

// A tourist edits their data and saves the travelers they reserve for
public interface ITouristService
{
    Task<ApiResponse<TouristProfileResponse>> GetProfile(UserBasic user);

    Task<ApiResponse<TouristProfileResponse>> UpdateProfile(TouristProfileRequest request, UserBasic user);

    Task<ApiResponse<IdResponse>> CreateTraveler(UserIdentityRequest request, UserBasic user);

    Task<ApiResponse> UpdateTraveler(Guid id, UserIdentityRequest request, UserBasic user);

    Task<ApiResponse> DeleteTraveler(Guid id, UserBasic user);
}
