using TravelAgency.Core;
using TravelAgency.Domain.Offers;
using TravelAgency.Domain.Payments;

namespace TravelAgency.Domain.Packages;

public class Package : Entity
{
    public Package(string name, string description, decimal discount = 0)
    {
        Name = name;
        Description = description;
        Discount = discount;
    }

    public string Name { get; set; }
    public decimal Discount { get; set; }

    // the price of the offers with the discount, kept by the services when the offers, their prices
    // or the discount change (CalculatePrice), so it can be read and filtered with OData
    public decimal Price { get; set; }

    // ISO 4217 code of the price
    public string Currency { get; set; } = "USD";

    public string Description { get; set; }

    public bool IsSingleOffer { get; set; }

    // the offer of a single offer package, created and removed with it
    public Guid? SingleOfferId { get; set; }

    public Offer? SingleOffer { get; set; }

    public ICollection<HotelOffer> HotelOffers { get; set; } = null!;

    public ICollection<ExcursionOffer> ExcursionOffers { get; set; } = null!;

    public ICollection<FlightOffer> FlightOffers { get; set; } = null!;

    public ICollection<Reserve> Reserves { get; set; } = null!;

    // the sum of the prices of the offers with the discount, rounded once to cents
    public decimal CalculatePrice()
    {
        var offers = HotelOffers.Sum(h => h.Price) + ExcursionOffers.Sum(e => e.Price) +
                     FlightOffers.Sum(f => f.Price);

        return Money.Round(offers * (100 - Discount) / 100);
    }

    public long StartDate()
    {
        var hotel = HotelOffers.Count == 0 ? long.MaxValue : HotelOffers.Min(h => h.StartDate);
        var excursion = ExcursionOffers.Count == 0 ? long.MaxValue : ExcursionOffers.Min(e => e.StartDate);
        var flight = FlightOffers.Count == 0 ? long.MaxValue : FlightOffers.Min(f => f.StartDate);

        var values = new[] { hotel, excursion, flight };

        return values.Min();
    }

    public long EndDate()
    {
        var hotel = HotelOffers.Count == 0 ? long.MinValue : HotelOffers.Max(h => h.EndDate);
        var excursion = ExcursionOffers.Count == 0 ? long.MaxValue : ExcursionOffers.Max(e => e.EndDate);
        var flight = FlightOffers.Count == 0 ? long.MaxValue : FlightOffers.Max(f => f.EndDate);

        var values = new[] { hotel, excursion, flight };

        return values.Max();
    }
}