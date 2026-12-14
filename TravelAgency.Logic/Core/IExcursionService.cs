using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Core;

public interface IExcursionService
{
    Task<ApiResponse<IdResponse>> CreateExcursion(ExcursionRequest excursion, UserBasic user);
    Task<ApiResponse> UpdateExcursion(Guid id, ExcursionRequest excursion, UserBasic user);
    Task<ApiResponse> DeleteExcursion(Guid id, UserBasic user);
}