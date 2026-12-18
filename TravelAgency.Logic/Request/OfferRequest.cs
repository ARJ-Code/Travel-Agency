using TravelAgency.Domain.Offers;

namespace TravelAgency.Logic.Request;

public abstract class OfferRequest<T> where T : Offer
{
    public string Name { get; set; } = null!;

    public int Availability { get; set; } = 0;

    public string Description { get; set; } = null!;

    public decimal Price { get; set; } = 0;

    // both or none: an offer without dates
    public DateTimeOffset? StartDate { get; set; }

    public DateTimeOffset? EndDate { get; set; }

    // the end of the sale of an offer without dates (optional)
    public DateTimeOffset? SaleUntil { get; set; }

    public Guid ImageId { get; set; }

    public List<Guid> Facilities { get; set; } = null!;

    public abstract T Offer(Guid agencyId, T? offer = null);
}

public class HotelOfferRequest : OfferRequest<HotelOffer>
{
    public Guid HotelId { get; set; }

    public override HotelOffer Offer(Guid agencyId, HotelOffer? hotelOffer = null)
    {
        hotelOffer ??= new HotelOffer(Name, Availability, Description, Price, StartDate?.ToUniversalTime(),
            EndDate?.ToUniversalTime(), agencyId, HotelId,
            ImageId);
        hotelOffer.Name = Name;
        hotelOffer.Availability = Availability;
        hotelOffer.Description = Description;
        hotelOffer.Price = Price;
        // PostgreSQL stores timestamptz in UTC
        hotelOffer.StartDate = StartDate?.ToUniversalTime();
        hotelOffer.EndDate = EndDate?.ToUniversalTime();
        hotelOffer.SaleUntil = SaleUntil?.ToUniversalTime();
        hotelOffer.HotelId = HotelId;
        hotelOffer.ImageId = ImageId;

        return hotelOffer;
    }
}

public class ExcursionOfferRequest : OfferRequest<ExcursionOffer>
{
    public Guid ExcursionId { get; set; }

    public override ExcursionOffer Offer(Guid agencyId, ExcursionOffer? excursionOffer = null)
    {
        excursionOffer ??= new ExcursionOffer(Name, Availability, Description, Price, StartDate?.ToUniversalTime(),
            EndDate?.ToUniversalTime(), agencyId,
            ExcursionId, ImageId);
        excursionOffer.Name = Name;
        excursionOffer.Availability = Availability;
        excursionOffer.Description = Description;
        excursionOffer.Price = Price;
        excursionOffer.StartDate = StartDate?.ToUniversalTime();
        excursionOffer.EndDate = EndDate?.ToUniversalTime();
        excursionOffer.SaleUntil = SaleUntil?.ToUniversalTime();
        excursionOffer.ExcursionId = ExcursionId;
        excursionOffer.ImageId = ImageId;

        return excursionOffer;
    }
}

public class FlightOfferRequest : OfferRequest<FlightOffer>
{
    public Guid FlightId { get; set; }

    public override FlightOffer Offer(Guid agencyId, FlightOffer? flightOffer = null)
    {
        flightOffer ??= new FlightOffer(Name, Availability, Description, Price, StartDate?.ToUniversalTime(),
            EndDate?.ToUniversalTime(), agencyId, FlightId,
            ImageId);
        flightOffer.Name = Name;
        flightOffer.Availability = Availability;
        flightOffer.Description = Description;
        flightOffer.Price = Price;
        flightOffer.StartDate = StartDate?.ToUniversalTime();
        flightOffer.EndDate = EndDate?.ToUniversalTime();
        flightOffer.SaleUntil = SaleUntil?.ToUniversalTime();
        flightOffer.FlightId = FlightId;
        flightOffer.ImageId = ImageId;

        return flightOffer;
    }
}