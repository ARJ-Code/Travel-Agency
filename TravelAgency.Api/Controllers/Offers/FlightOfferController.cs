using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Offers;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;

namespace TravelAgency.Api.Controllers.Offers;

public class FlightOfferController : OfferController<FlightOffer, FlightOfferRequest>
{
    public FlightOfferController(IOfferService<FlightOffer> offerService, IQueryEntity<FlightOffer> query)
        : base(offerService, query)
    {
    }
}
