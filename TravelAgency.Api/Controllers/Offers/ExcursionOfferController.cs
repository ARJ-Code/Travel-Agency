using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Offers;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;

namespace TravelAgency.Api.Controllers.Offers;

public class ExcursionOfferController : OfferController<ExcursionOffer, ExcursionOfferRequest>
{
    public ExcursionOfferController(IOfferService<ExcursionOffer> offerService, IQueryEntity<ExcursionOffer> query)
        : base(offerService, query)
    {
    }
}
