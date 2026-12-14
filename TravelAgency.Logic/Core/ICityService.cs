using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Core;

public interface ICityService
{
    public Task<ApiResponse<IdResponse>> CreateCity(CityRequest cityRequest, UserBasic userBasic);

    public Task<ApiResponse> UpdateCity(Guid id, CityRequest cityRequest, UserBasic userBasic);

    public Task<ApiResponse> DeleteCity(Guid id, UserBasic userBasic);
}