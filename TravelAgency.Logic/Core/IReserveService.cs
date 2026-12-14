using TravelAgency.Core;
using TravelAgency.Domain.Payments;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Core;

public interface IReserveService<T1, T2> where T1 : Reserve where T2 : Payment
{
    Task<ApiResponse<IdResponse>> CreateReserve(ReserveRequest<T1, T2> request, UserBasic userBasic);
}