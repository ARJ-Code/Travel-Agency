using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using TravelAgency.Api.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain;

namespace TravelAgency.Api.Controllers.Catalogs;

// The countries of ISO 3166-1 (read only), for the country of cities and agencies and the nationality of
// people: GET /Country?$orderby=NameEs, GET /Country/CU
[ApiController]
[Route("[controller]")]
[AllowAnonymous]
public class CountryController : TravelAgencyController
{
    // every country in one page (there are 249)
    public const int PageSize = MaxCatalogPageSize;

    private readonly IQueryEntity<Country> _query;

    public CountryController(IQueryEntity<Country> query)
    {
        _query = query;
    }

    [HttpGet]
    public async Task<IActionResult> Get(ODataQueryOptions<Country> options) =>
        OdataResponse(await _query.Get(CurrentUser), options, pageSize: PageSize);

    [HttpGet("{code}")]
    public async Task<IActionResult> Get(string code, ODataQueryOptions<Country> options) =>
        OdataSingleResponse(await _query.Get(CurrentUser), options, x => x.Code == code.ToUpperInvariant());
}
