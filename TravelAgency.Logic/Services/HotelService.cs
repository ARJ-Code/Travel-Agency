using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase;
using TravelAgency.Domain.Services;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Services;

public class HotelService : IHotelService
{
    private readonly TravelAgencyContext _context;

    public HotelService(TravelAgencyContext context)
    {
        _context = context;
    }

    public async Task<ApiResponse<IdResponse>> CreateHotel(HotelRequest hotel, UserBasic user)
    {
        if (!Helpers.CheckPermissions(user))
            return new Forbidden<IdResponse>(Messages.NoPermission);

        if (await _context.Hotels.AnyAsync(h => h.Name == hotel.Name))
            return new Conflict<IdResponse>(Messages.HotelExists);

        var response = await CreateHotel(hotel);
        if (!response.Ok) return response.ConvertApiResponse<IdResponse>();

        var entity = response.Value!;
        _context.Hotels.Add(entity);
        await _context.SaveChangesAsync();

        return new ApiResponse<IdResponse>(new IdResponse { Id = entity.Id });
    }

    public async Task<ApiResponse> UpdateHotel(Guid id, HotelRequest hotelRequest, UserBasic user)
    {
        if (!Helpers.CheckPermissions(user))
            return new Forbidden(Messages.NoPermission);

        var hotel = await _context.Hotels.Include(x => x.TouristPlace).Include(x => x.OverNightExcursions)
            .Include(x => x.Offers).Where(x => x.Id == id).FirstOrDefaultAsync();
        if (hotel is null)
            return new NotFound(Messages.HotelNotFound);

        if (await _context.Hotels.AnyAsync(h => h.Name == hotel.Name && id != h.Id))
            return new Conflict(Messages.HotelExists);

        var inUse = CheckDependency(hotel);
        if (!inUse.Ok) return inUse;

        var response = await CreateHotel(hotelRequest, hotel);
        if (!response.Ok) return response.ConvertApiResponse();

        var newHotel = response.Value!;
        newHotel.Id = id;

        _context.Update(newHotel);
        await _context.SaveChangesAsync();

        return new ApiResponse();
    }

    public async Task<ApiResponse> DeleteHotel(Guid id, UserBasic user)
    {
        if (!Helpers.CheckPermissions(user))
            return new Forbidden(Messages.NoPermission);

        var hotel = await _context.Hotels.Include(x => x.TouristPlace).Include(x => x.OverNightExcursions)
            .Include(x => x.Offers).Where(x => x.Id == id).FirstOrDefaultAsync();
        if (hotel is null)
            return new NotFound(Messages.HotelNotFound);

        var inUse = CheckDependency(hotel);
        if (!inUse.Ok) return inUse;

        _context.Hotels.Remove(hotel);
        await _context.SaveChangesAsync();
        return new ApiResponse();
    }

    private async Task<ApiResponse<Hotel>> CreateHotel(HotelRequest request, Hotel? hotel = null)
    {
        hotel = request.Hotel(hotel);
        var touristPlace = await _context.TouristPlaces.FindAsync(request.TouristPlaceId);
        if (touristPlace is null) return new BadRequest<Hotel>(Messages.TouristPlaceNotFound);

        hotel.TouristPlace = touristPlace;

        return new ApiResponse<Hotel>(hotel);
    }

    private ApiResponse CheckDependency(Hotel hotel)
    {
        if (hotel.Offers.Count != 0)
            return new BadRequest(Messages.HotelHasOffer);
        if (hotel.OverNightExcursions.Count != 0)
            return new BadRequest(Messages.HotelHasExcursion);

        return new ApiResponse();
    }
}