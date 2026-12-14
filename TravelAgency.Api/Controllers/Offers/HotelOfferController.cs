using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Offers;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;

namespace TravelAgency.Api.Controllers.Offers;

public class HotelOfferController : OfferController<HotelOffer, HotelOfferRequest>
{
    public HotelOfferController(IOfferService<HotelOffer> offerService, IQueryEntity<HotelOffer> query)
        : base(offerService, query)
    {
    }
}
