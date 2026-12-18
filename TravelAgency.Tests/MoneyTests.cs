using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

[Collection(nameof(ApiCollection))]
public class MoneyTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public MoneyTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    // with double, 10.10 + 20.20 at 50% was 15.149999999999999 and 0.05 at 50% rounded to even (0.02)
    [Theory]
    [InlineData(50, 15.15, 10.10, 20.20)]
    [InlineData(50, 0.03, 0.05)]
    [InlineData(15, 84.99, 33.33, 33.33, 33.33)]
    [InlineData(0, 0.30, 0.10, 0.20)]
    public async Task The_price_of_a_package_is_rounded_once_to_cents(double discount, double expected,
        params double[] prices)
    {
        var agency = await _scenario.Agency();
        var offers = new List<Guid>();
        foreach (var price in prices)
            offers.Add(await _scenario.HotelOffer(agency, price: (decimal)price));

        var id = await _scenario.Package(agency, (decimal)discount, offers.ToArray());

        var package = await Scenario.Value(await _scenario.Client().GetAsync($"Package/{id}?$select=price,currency"));
        Assert.Equal((decimal)expected, package.GetProperty("price").GetDecimal());
        Assert.Equal("USD", package.GetProperty("currency").GetString());
    }

    [Fact]
    public async Task A_reserve_pays_the_price_of_the_package_in_its_currency()
    {
        var agency = await _scenario.Agency();
        var package = await _scenario.Package(agency, 50, await _scenario.HotelOffer(agency, price: 10.10m),
            await _scenario.HotelOffer(agency, price: 20.20m));

        var response = await _scenario.ReservePackage(await _scenario.Tourist(), package);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var reserve = (await Scenario.Value(response)).GetProperty("id").GetGuid();
        var payment = await _factory.WithContext(context => context.ReserveTourists
            .Where(r => r.Id == reserve).Select(r => r.Payment).SingleAsync());
        Assert.Equal(15.15m, payment.Price);
        Assert.Equal("USD", payment.Currency);
    }

    [Fact]
    public async Task A_reserve_pays_the_package_for_every_person()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency, price: 33.33m);

        var response = await _scenario.ReserveOffer(await _scenario.Tourist(), offer, people: 3);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var reserve = (await Scenario.Value(response)).GetProperty("id").GetGuid();
        var payment = await _factory.WithContext(context => context.ReserveTourists
            .Where(r => r.Id == reserve).Select(r => r.Payment).SingleAsync());
        Assert.Equal(99.99m, payment.Price);
    }

    [Fact]
    public async Task Changing_the_price_of_an_offer_changes_the_price_of_its_package()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency, price: 100);
        var stored = await _factory.WithContext(context => context.HotelOffers.SingleAsync(o => o.Id == offer));

        var response = await _scenario.Client(agency).PutAsJsonAsync($"HotelOffer/{offer}", new HotelOfferRequest
        {
            Name = stored.Name, Availability = stored.Availability, Description = stored.Description,
            Price = 80.55m, StartDate = stored.StartDate, EndDate = stored.EndDate, ImageId = stored.ImageId,
            Facilities = [], HotelId = stored.HotelId
        });

        Assert.True(response.IsSuccessStatusCode);
        var package = await _factory.WithContext(context =>
            context.Packages.SingleAsync(p => p.SingleOfferId == offer));
        Assert.Equal(80.55m, package.Price);
    }

    [Fact]
    public async Task A_price_with_more_than_two_decimals_is_rejected()
    {
        var agency = await _scenario.Agency();

        var response = await _scenario.Client(agency).PostAsJsonAsync("HotelOffer", new HotelOfferRequest
        {
            Name = Scenario.Unique("offer"), Availability = 1, Description = "Description", Price = 10.005m,
            StartDate = Scenario.InDays(10), EndDate = Scenario.InDays(15), ImageId = await _scenario.Image(),
            Facilities = [], HotelId = await _scenario.Hotel()
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Scenario.Value(response)).GetProperty("errors").TryGetProperty("price", out _));
    }

    [Fact]
    public async Task A_discount_with_more_than_two_decimals_is_rejected()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);

        var response = await _scenario.Client(agency).PostAsJsonAsync("Package", new PackageRequest
        {
            Name = Scenario.Unique("package"), Description = "Description", Discount = 12.345m,
            HotelOffers = [offer], ExcursionOffers = [], FlightOffers = []
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Scenario.Value(response)).GetProperty("errors").TryGetProperty("discount", out _));
    }
}
