using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelAgency.Api.Core;
using TravelAgency.Core;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Tourists;

namespace TravelAgency.Api.Controllers.Tourists;

[ApiController]
[Route("[controller]")]
[Authorize(Roles = Roles.Tourist)]
public class TouristController : TravelAgencyController
{
    private readonly ITouristService _touristService;
    private readonly IPaymentMethodService _paymentMethods;

    public TouristController(ITouristService touristService, IPaymentMethodService paymentMethods)
    {
        _touristService = touristService;
        _paymentMethods = paymentMethods;
    }

    [HttpGet("me")]
    public async Task<IActionResult> Get()
    {
        var user = CurrentUser!;
        return ToResponse(await _touristService.GetProfile(user));
    }

    [HttpPut("me")]
    public async Task<IActionResult> Update([FromBody] TouristProfileRequest request)
    {
        var user = CurrentUser!;
        return ToResponse(await _touristService.UpdateProfile(request, user));
    }

    // the payment methods saved in Stripe (only their labels), the default one first
    [HttpGet("me/payment-methods")]
    public async Task<IActionResult> PaymentMethods()
    {
        return ToResponse(await _paymentMethods.List(CurrentUser!));
    }

    [HttpDelete("me/payment-methods/{id}")]
    public async Task<IActionResult> DeletePaymentMethod(Guid id)
    {
        return ToResponse(await _paymentMethods.Delete(id, CurrentUser!));
    }

    [HttpPost("me/payment-methods/{id}/default")]
    public async Task<IActionResult> SetDefaultPaymentMethod(Guid id)
    {
        return ToResponse(await _paymentMethods.SetDefault(id, CurrentUser!));
    }
}
