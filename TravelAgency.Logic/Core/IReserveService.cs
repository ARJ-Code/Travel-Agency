using TravelAgency.Core;
using TravelAgency.Domain.Payments;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Response;

namespace TravelAgency.Logic.Core;

public interface IReserveService<T1, T2> where T1 : Reserve where T2 : Payment
{
    Task<ApiResponse<ReserveResponse>> CreateReserve(ReserveRequest<T1, T2> request, UserBasic userBasic);
}

// The online reserves of tourists: paid with Stripe, confirmed after the payment and expired when the
// tourist does not pay in time
public interface IReserveTouristService : IReserveService<ReserveTourist, PaymentOnline>
{
    // the cart of the tourist, reserved at once and paid with one payment
    Task<ApiResponse<CheckoutResponse>> Checkout(CheckoutRequest request, UserBasic user);

    // the payment of a reserve still pending, to pay it again in Stripe.js (the client closed it)
    Task<ApiResponse<ReserveResponse>> Payment(Guid id, UserBasic user);

    // after the tourist paid in Stripe.js: confirms the reserve if Stripe says it is paid (idempotent)
    Task<ApiResponse<ReserveResponse>> Confirm(Guid id, UserBasic user);

    // the pending reserves whose time ran out: releases their places (the paid ones are confirmed instead)
    Task<int> ExpireDue(DateTimeOffset now);
}