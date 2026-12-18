using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Formatter;
using Microsoft.AspNetCore.OData.Query;
using TravelAgency.Api.Core;
using TravelAgency.Core;
using TravelAgency.DataBase.Core;
using TravelAgency.Domain.Packages;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;

namespace TravelAgency.Api.Controllers.Packages;

[ApiController]
[Route("[controller]")]
[Authorize(Policy = Policies.AgencyManager)]
public class PackageController : TravelAgencyController
{
    private readonly IPackageService _packageService;

    private readonly IQueryEntity<Package> _query;

    public PackageController(IPackageService packageService,
        IQueryEntity<Package> query)
    {
        _packageService = packageService;
        _query = query;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Get(ODataQueryOptions<Package> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataResponse(response, options);
    }

    // every row that matches the filter, as CSV or Excel (#35): ?format=csv|xlsx&$filter=...&$orderby=...&$select=...
    [HttpGet("export")]
    [AllowAnonymous]
    public async Task<IActionResult> Export(ODataQueryOptions<Package> options, [FromQuery] ExportRequest export) =>
        await ExportResponse(await _query.Get(CurrentUser), options, export, "packages", personalData: false);

    [HttpGet("{key}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get([FromODataUri] Guid key, ODataQueryOptions<Package> options)
    {
        var user = CurrentUser;
        var response = await _query.Get(user);

        return OdataSingleResponse(response, options, x => x.Id == key);
    }


    [HttpPost]
    public async Task<IActionResult> CreatePackage([FromBody] PackageRequest request)
    {
        var user = CurrentUser;
        return ToCreated(await _packageService.CreatePackage(request, user!));
    }

    [HttpPost("{id}/republish")]
    public async Task<IActionResult> Republish(Guid id, [FromBody] RepublishPackageRequest request) =>
        ToCreated(await _packageService.Republish(id, request, CurrentUser!));

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdatePackage(Guid id, [FromBody] PackageRequest request)
    {
        var user = CurrentUser;
        return ToResponse(await _packageService.UpdatePackage(id, request, user!));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeletePackage(Guid id)
    {
        var user = CurrentUser;
        return ToResponse(await _packageService.RemovePackage(id, user!));
    }

    [HttpPatch("{id}/activation")]
    public async Task<IActionResult> Activation(Guid id, [FromBody] ActivationRequest request)
    {
        var user = CurrentUser;
        return ToResponse(await _packageService.SetActive(id, request.IsActive!.Value, user!));
    }
}