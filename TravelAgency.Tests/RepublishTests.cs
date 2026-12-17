using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

[Collection(nameof(ApiCollection))]
public class RepublishTests(ApiFactory factory)
{
    private readonly Scenario _scenario = new(factory);

    [Fact]
    public async Task Only_the_owning_agency_can_republish_a_dated_offer_with_valid_dates()
    {
        var owner = await _scenario.Agency();
        var id = await _scenario.HotelOffer(owner);
        var path = $"HotelOffer/{id}/republish";
        var start = Scenario.InDays(25);
        var request = new { startDate = start, endDate = start.AddDays(2), availability = 2, price = 40 };
        var client = _scenario.Client(owner);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _scenario.Client(await _scenario.Agency()).PostAsJsonAsync(path, request)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync(path, new { startDate = start, endDate = start.AddDays(-1) })).StatusCode);
        var result = await client.PostAsJsonAsync(path, request);
        Assert.Equal(HttpStatusCode.Created, result.StatusCode);
        var copyId = (await Scenario.Value(result)).GetProperty("id").GetGuid();
        var copy = await factory.WithContext(db => db.HotelOffers.SingleAsync(o => o.Id == copyId));
        var source = await factory.WithContext(db => db.HotelOffers.SingleAsync(o => o.Id == id));
        Assert.Equal(source.HotelId, copy.HotelId);
        Assert.Equal(source.Name, copy.Name);
        Assert.Equal(source.ImageId, copy.ImageId);
        Assert.NotEqual(source.StartDate, copy.StartDate);
        Assert.Equal(40m, copy.Price);
        Assert.Equal(2, copy.Availability);
        Assert.Equal(0, copy.Reserved);
        Assert.True(await factory.WithContext(db => db.Packages.AnyAsync(p => p.SingleOfferId == copyId)));
    }

    [Fact]
    public async Task Package_editions_shift_each_offer_and_reject_mixed_open_offers_atomically()
    {
        var owner = await _scenario.Agency();
        var first = await _scenario.HotelOffer(owner);
        var second = await _scenario.HotelOffer(owner, startsInDays: 15);
        var package = await _scenario.Package(owner, 10, first, second);
        var client = _scenario.Client(owner);
        var start = Scenario.InDays(30);
        var request = new { startDate = start };
        var response = await client.PostAsJsonAsync($"Package/{package}/republish", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var copyId = (await Scenario.Value(response)).GetProperty("id").GetGuid();
        var copy = await factory.WithContext(db => db.Packages.Include(p => p.HotelOffers).SingleAsync(p => p.Id == copyId));
        var source = await factory.WithContext(db => db.Packages.Include(p => p.HotelOffers).SingleAsync(p => p.Id == package));
        Assert.Equal(source.Price, copy.Price);
        Assert.Equal(2, copy.HotelOffers.Count);
        foreach (var original in source.HotelOffers)
        {
            var shifted = Assert.Single(copy.HotelOffers, o => o.Name == original.Name);
            Assert.NotEqual(original.Id, shifted.Id);
            Assert.Equal(original.EndDate - original.StartDate, shifted.EndDate - shifted.StartDate);
            Assert.Equal(copy.HotelOffers.Min(o => o.StartDate) - source.HotelOffers.Min(o => o.StartDate), shifted.StartDate - original.StartDate);
        }

        var mixed = await _scenario.Package(owner, 10, first, await _scenario.OpenHotelOffer(owner));
        var before = await factory.WithContext(db => db.Offers.CountAsync(o => o.AgencyId == owner.AgencyId));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync($"Package/{mixed}/republish", request)).StatusCode);
        Assert.Equal(before, await factory.WithContext(db => db.Offers.CountAsync(o => o.AgencyId == owner.AgencyId)));
    }
}
