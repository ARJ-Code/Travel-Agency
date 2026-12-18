using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Offers;

namespace TravelAgency.DataBase.Queries.Offers;

// The offers that can be sold, plus the inactive ones for who manages them: the admins and managers of
// their agency and the users of the app.
public abstract class OfferQuery<T> : IQueryEntity<T> where T : Offer
{
    private readonly TravelAgencyContext _context;

    protected OfferQuery(TravelAgencyContext context)
    {
        _context = context;
    }

    protected abstract Expression<Func<T, bool>> Sellable { get; }

    public async Task<ApiResponse<IQueryable<T>>> Get(UserBasic? userBasic)
    {
        var offers = _context.Set<T>().AsNoTracking();

        if (userBasic?.Role is Roles.AdminApp or Roles.EmployeeApp)
            return new ApiResponse<IQueryable<T>>(offers);

        if (userBasic?.Role is Roles.AdminAgency or Roles.ManagerAgency)
        {
            var agencyId = await _context.UserAgencies.Where(u => u.Id == userBasic.Id).Select(u => (Guid?)u.AgencyId)
                .FirstOrDefaultAsync();
            if (agencyId is not null)
                return new ApiResponse<IQueryable<T>>(offers.Where(Sellable.Or(o => o.AgencyId == agencyId)));
        }

        return new ApiResponse<IQueryable<T>>(offers.Where(Sellable));
    }
}

public class HotelOfferQuery(TravelAgencyContext context) : OfferQuery<HotelOffer>(context)
{
    protected override Expression<Func<HotelOffer, bool>> Sellable => Queries.Sellable.HotelOffer;
}

public class ExcursionOfferQuery(TravelAgencyContext context) : OfferQuery<ExcursionOffer>(context)
{
    protected override Expression<Func<ExcursionOffer, bool>> Sellable => Queries.Sellable.ExcursionOffer;
}

public class FlightOfferQuery(TravelAgencyContext context) : OfferQuery<FlightOffer>(context)
{
    protected override Expression<Func<FlightOffer, bool>> Sellable => Queries.Sellable.FlightOffer;
}
