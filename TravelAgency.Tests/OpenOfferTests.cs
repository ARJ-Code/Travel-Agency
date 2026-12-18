using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// offers without fixed dates: sold until their SaleUntil (or always), reserved with a date of the trip
[Collection(nameof(ApiCollection))]
public class OpenOfferTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public OpenOfferTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    [Fact]
    public async Task An_offer_without_dates_is_listed_and_reserved_with_a_travel_date()
    {
        var offer = await _scenario.OpenHotelOffer(await _scenario.Agency());
        var travelDate = Scenario.InDays(400);

        var listed = await Scenario.Value(await _scenario.Client().GetAsync(
            $"HotelOffer?$select=startDate,endDate,saleUntil&$filter=id eq {offer} and startDate eq null"));
        var response = await _scenario.ReserveOffer(await _scenario.Tourist(), offer, travelDate: travelDate);

        Assert.Single(listed.EnumerateArray());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await Scenario.Value(response)).GetProperty("id").GetGuid();
        var stored = await _factory.WithContext(context =>
            context.Reserves.Where(r => r.Id == id).Select(r => r.TravelDate).SingleAsync());
        Assert.Equal(travelDate.ToUnixTimeMilliseconds(), stored!.Value.ToUnixTimeMilliseconds());
    }

    [Fact]
    public async Task An_offer_without_dates_needs_a_travel_date()
    {
        var offer = await _scenario.OpenHotelOffer(await _scenario.Agency());

        var response = await _scenario.ReserveOffer(await _scenario.Tourist(), offer);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_offer_with_dates_does_not_take_a_travel_date()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());

        var response = await _scenario.ReserveOffer(await _scenario.Tourist(), offer, travelDate: Scenario.InDays(12));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_travel_date_is_in_the_future_and_within_the_sale()
    {
        var offer = await _scenario.OpenHotelOffer(await _scenario.Agency(), saleUntil: Scenario.InDays(30));
        var tourist = await _scenario.Tourist();

        var past = await _scenario.ReserveOffer(tourist, offer, travelDate: Scenario.InDays(-1));
        var afterTheSale = await _scenario.ReserveOffer(tourist, offer, travelDate: Scenario.InDays(31));
        var withinTheSale = await _scenario.ReserveOffer(tourist, offer, travelDate: Scenario.InDays(29));

        Assert.Equal(HttpStatusCode.BadRequest, past.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, afterTheSale.StatusCode);
        Assert.Equal(HttpStatusCode.Created, withinTheSale.StatusCode);
    }

    [Fact]
    public async Task An_offer_is_not_sold_after_its_sale_ends()
    {
        var offer = await _scenario.OpenHotelOffer(await _scenario.Agency(), saleUntil: Scenario.InDays(30));
        await _factory.WithContext(context => context.Offers.Where(o => o.Id == offer)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.SaleUntil, Scenario.InDays(-1))));

        var response = await _scenario.ReserveOffer(await _scenario.Tourist(), offer, travelDate: Scenario.InDays(5));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_package_of_offers_without_dates_takes_a_travel_date()
    {
        var agency = await _scenario.Agency();
        var package = await _scenario.Package(agency, 0, await _scenario.OpenHotelOffer(agency),
            await _scenario.OpenHotelOffer(agency));

        var response = await _scenario.ReservePackage(await _scenario.Tourist(), package,
            travelDate: Scenario.InDays(60));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task A_package_with_offers_with_and_without_dates_expires_with_the_first_dated_one()
    {
        var agency = await _scenario.Agency();
        var dated = await _scenario.HotelOffer(agency);
        var package = await _scenario.Package(agency, 0, dated, await _scenario.OpenHotelOffer(agency));
        var tourist = await _scenario.Tourist();

        // its dates are the ones of the dated offer: no travel date
        var beforeItStarts = await _scenario.ReservePackage(tourist, package);
        await _factory.WithContext(context => context.Offers.Where(o => o.Id == dated)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.StartDate, Scenario.InDays(-1))));
        var afterItStarts = await _scenario.ReservePackage(tourist, package);

        Assert.Equal(HttpStatusCode.Created, beforeItStarts.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, afterItStarts.StatusCode);
    }

    [Theory]
    [InlineData(true, false, false, "endDate")]
    [InlineData(false, true, false, "startDate")]
    [InlineData(true, true, true, "saleUntil")]
    public async Task An_offer_has_both_dates_or_none(bool start, bool end, bool saleUntil, string error)
    {
        var agency = await _scenario.Agency();

        var response = await _scenario.Client(agency).PostAsJsonAsync("HotelOffer", new HotelOfferRequest
        {
            Name = Scenario.Unique("offer"), Availability = 1, Description = "Description", Price = 10,
            StartDate = start ? Scenario.InDays(10) : null, EndDate = end ? Scenario.InDays(15) : null,
            SaleUntil = saleUntil ? Scenario.InDays(5) : null, ImageId = await _scenario.Image(),
            Facilities = [], HotelId = await _scenario.Hotel()
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Scenario.Value(response)).GetProperty("errors").TryGetProperty(error, out _));
    }
}
