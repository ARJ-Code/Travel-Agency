using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Core;

public interface IHotelService
{
    Task<ApiResponse<IdResponse>> CreateHotel(HotelRequest hotel, UserBasic user);
    Task<ApiResponse> UpdateHotel(Guid id, HotelRequest hotel, UserBasic user);
    Task<ApiResponse> DeleteHotel(Guid id, UserBasic user);
}