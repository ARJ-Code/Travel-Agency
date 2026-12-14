using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

[Collection(nameof(ApiCollection))]
public class OfferTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public OfferTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    [Fact]
    public async Task An_offer_creates_its_single_offer_package()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());

        var package = await _factory.WithContext(context =>
            context.Packages.SingleOrDefaultAsync(p => p.SingleOfferId == offer));

        Assert.NotNull(package);
        Assert.True(package.IsSingleOffer);
    }

    [Fact]
    public async Task Renaming_an_offer_keeps_its_package()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);
        var stored = await _factory.WithContext(context => context.HotelOffers.SingleAsync(o => o.Id == offer));
        var name = Scenario.Unique("renamed");

        var response = await _scenario.Client(agency).PutAsJsonAsync($"HotelOffer/{offer}", new HotelOfferRequest
        {
            Name = name, Availability = stored.Availability, Description = stored.Description, Price = stored.Price,
            StartDate = stored.StartDate, EndDate = stored.EndDate, ImageId = stored.ImageId, Facilities = [],
            HotelId = stored.HotelId
        });

        Assert.True(response.IsSuccessStatusCode);
        var package = await _factory.WithContext(context =>
            context.Packages.SingleAsync(p => p.SingleOfferId == offer));
        Assert.Equal(name, package.Name);
    }

    [Fact]
    public async Task Deleting_an_offer_deletes_its_package()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);

        var response = await _scenario.Client(agency).DeleteAsync($"HotelOffer/{offer}");

        Assert.True(response.IsSuccessStatusCode);
        Assert.False(await _factory.WithContext(context => context.Offers.AnyAsync(o => o.Id == offer)));
        Assert.False(await _factory.WithContext(context => context.Packages.AnyAsync(p => p.SingleOfferId == offer)));
    }

    [Fact]
    public async Task A_reserved_offer_cannot_be_deleted()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);
        (await _scenario.ReserveOffer(await _scenario.Tourist(), offer)).EnsureSuccessStatusCode();

        var response = await _scenario.Client(agency).DeleteAsync($"HotelOffer/{offer}");

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(await _factory.WithContext(context => context.Offers.AnyAsync(o => o.Id == offer)));
    }
}
