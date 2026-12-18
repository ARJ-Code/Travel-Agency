using TravelAgency.DataBase;
using TravelAgency.Domain.Offers;
using TravelAgency.Domain.Packages;

namespace TravelAgency.Logic.Offers;

internal static class OfferEdition
{
    internal static Offer Copy(TravelAgencyContext context, Offer source, DateTimeOffset start, DateTimeOffset end,
        int availability, decimal price)
    {
        Offer copy = source switch
        {
            HotelOffer o => new HotelOffer(o.Name, availability, o.Description, price, start, end,
                o.AgencyId, o.HotelId, o.ImageId),
            FlightOffer o => new FlightOffer(o.Name, availability, o.Description, price, start, end,
                o.AgencyId, o.FlightId, o.ImageId),
            ExcursionOffer o => new ExcursionOffer(o.Name, availability, o.Description, price, start, end,
                o.AgencyId, o.ExcursionId, o.ImageId),
            _ => throw new InvalidOperationException("Unknown offer type")
        };
        copy.Facilities = source.Facilities.ToList();
        copy.Currency = source.Currency;
        var single = Package(copy.Name, copy.Description, 0, copy.Currency, [copy]);
        single.IsSingleOffer = true;
        single.SingleOffer = copy;
        context.Packages.Add(single);
        return copy;
    }

    internal static Package Package(string name, string description, decimal discount, string currency,
        IReadOnlyList<Offer> offers)
    {
        var package = new Package(name, description, discount)
        {
            HotelOffers = offers.OfType<HotelOffer>().ToList(),
            FlightOffers = offers.OfType<FlightOffer>().ToList(),
            ExcursionOffers = offers.OfType<ExcursionOffer>().ToList(),
            Currency = currency
        };
        package.Price = package.CalculatePrice();
        return package;
    }
}
