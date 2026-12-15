using System.Linq.Expressions;
using TravelAgency.Domain.Offers;
using TravelAgency.Domain.Packages;

namespace TravelAgency.DataBase.Queries;

// What can be sold: an offer while it and its service are active, a package while it and every one of
// its offers are. The public queries show only these and the reserves accept only these.
public static class Sellable
{
    public static readonly Expression<Func<HotelOffer, bool>> HotelOffer = o => o.IsActive && o.Hotel.IsActive;

    public static readonly Expression<Func<ExcursionOffer, bool>> ExcursionOffer =
        o => o.IsActive && o.Excursion.IsActive;

    public static readonly Expression<Func<FlightOffer, bool>> FlightOffer = o => o.IsActive && o.Flight.IsActive;

    // the conditions of the offers repeated inline: EF translates a lambda, not a reference to another one
    public static readonly Expression<Func<Package, bool>> Package = p => p.IsActive &&
        p.HotelOffers.All(o => o.IsActive && o.Hotel.IsActive) &&
        p.ExcursionOffers.All(o => o.IsActive && o.Excursion.IsActive) &&
        p.FlightOffers.All(o => o.IsActive && o.Flight.IsActive);
}
