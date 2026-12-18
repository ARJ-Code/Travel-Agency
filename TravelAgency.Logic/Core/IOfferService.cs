using TravelAgency.Core;
using TravelAgency.Domain.Offers;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Core;

public interface IOfferService<T> where T : Offer
{
    Task<ApiResponse<IdResponse>> Republish(Guid id, RepublishOfferRequest request, UserBasic user);

    Task<ApiResponse<IdResponse>> CreateOffer(OfferRequest<T> offer, UserBasic user);
    Task<ApiResponse> UpdateOffer(Guid id, OfferRequest<T> offer, UserBasic user);
    Task<ApiResponse> DeleteOffer(Guid id, UserBasic user);
    Task<ApiResponse> SetActive(Guid id, bool isActive, UserBasic user);
}