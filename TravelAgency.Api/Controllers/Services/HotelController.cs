using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Formatter;
using Microsoft.AspNetCore.OData.Query;
using TravelAgency.Api.Core;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Services;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;

namespace TravelAgency.Api.Controllers.Services;

[ApiController]
[Route("[controller]")]
[Authorize(Policy = Policies.App)]
public class HotelController : TravelAgencyController
{
    private readonly IHotelService _hotelService;

    private readonly IQueryEntity<Hotel> _query;

    private readonly ICatalogActivationService<Hotel> _activation;

    public HotelController(IHotelService hotelService, IQueryEntity<Hotel> query,
        ICatalogActivationService<Hotel> activation)
    {
        _hotelService = hotelService;
        _query = query;
        _activation = activation;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Get(ODataQueryOptions<Hotel> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataResponse(response, options);
    }

    // the rows of the current query of the table, as CSV or Excel (#35)
    [HttpGet("export")]
    [AllowAnonymous]
    public async Task<IActionResult> Export(ODataQueryOptions<Hotel> options, [FromQuery] ExportRequest export) =>
        await ExportResponse(await _query.Get(CurrentUser), options, export, "hotels");

    [HttpGet("{key}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get([FromODataUri] Guid key, ODataQueryOptions<Hotel> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataSingleResponse(response, options, x => x.Id == key);
    }

    [HttpPost]
    public async Task<IActionResult> CreateHotel([FromBody] HotelRequest hotel)
    {
        var user = CurrentUser;
        return ToCreated(await _hotelService.CreateHotel(hotel, user!));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateHotel(Guid id, [FromBody] HotelRequest hotel)
    {
        var user = CurrentUser;
        return ToResponse(await _hotelService.UpdateHotel(id, hotel, user!));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteHotel(Guid id)
    {
        var user = CurrentUser;
        return ToResponse(await _hotelService.DeleteHotel(id, user!));
    }

    [HttpPatch("{id}/activation")]
    public async Task<IActionResult> Activation(Guid id, [FromBody] ActivationRequest request)
    {
        var user = CurrentUser;
        return ToResponse(await _activation.SetActive(id, request.IsActive!.Value, user!));
    }
}