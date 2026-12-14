using System.Net;
using Microsoft.EntityFrameworkCore;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

[Collection(nameof(ApiCollection))]
public class ReserveTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public ReserveTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    [Fact]
    public async Task A_tourist_reserves_a_single_offer()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency(), availability: 5, price: 100);
        var tourist = await _scenario.Tourist();

        var response = await _scenario.ReserveOffer(tourist, offer, people: 2);

        Assert.True(response.IsSuccessStatusCode);
        var reserved = await _factory.WithContext(context =>
            context.Reserves.Where(r => r.Offers.Any(o => o.Id == offer)).SumAsync(r => r.Quantity));
        Assert.Equal(2, reserved);
    }

    [Fact]
    public async Task A_reserve_over_the_availability_is_rejected()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency(), availability: 2);
        var tourist = await _scenario.Tourist();

        var response = await _scenario.ReserveOffer(tourist, offer, people: 3);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_reserve_without_people_is_rejected()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var tourist = await _scenario.Tourist();

        var response = await _scenario.ReserveOffer(tourist, offer, people: 0);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(await _factory.WithContext(context => context.Reserves.AnyAsync(r => r.Offers.Any(o => o.Id == offer))));
    }

    [Fact]
    public async Task Concurrent_reserves_never_exceed_the_availability()
    {
        const int availability = 3;
        const int attempts = 12;
        var offer = await _scenario.HotelOffer(await _scenario.Agency(), availability);
        var tourists = await Task.WhenAll(Enumerable.Range(0, attempts).Select(_ => _scenario.Tourist()));

        var responses = await Task.WhenAll(tourists.Select(t => _scenario.ReserveOffer(t, offer)));

        Assert.Equal(availability, responses.Count(r => r.IsSuccessStatusCode));
        Assert.All(responses.Where(r => !r.IsSuccessStatusCode),
            r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        var reserved = await _factory.WithContext(context =>
            context.Reserves.Where(r => r.Offers.Any(o => o.Id == offer)).SumAsync(r => r.Quantity));
        Assert.Equal(availability, reserved);
        Assert.Equal(availability, await _factory.WithContext(context =>
            context.Offers.Where(o => o.Id == offer).Select(o => o.Reserved).SingleAsync()));
    }

    [Fact]
    public async Task An_offer_shows_its_reserved_places_but_not_its_reserves()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency(), availability: 5);
        (await _scenario.ReserveOffer(await _scenario.Tourist(), offer, people: 2)).EnsureSuccessStatusCode();

        var read = await _scenario.Client().GetAsync($"HotelOffer/{offer}?$select=availability,reserved");
        var expand = await _scenario.Client().GetAsync($"HotelOffer/{offer}?$expand=reserves");

        var value = await Scenario.Value(read);
        Assert.Equal(5, value.GetProperty("availability").GetInt32());
        Assert.Equal(2, value.GetProperty("reserved").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, expand.StatusCode);
    }

    [Fact]
    public async Task A_rejected_reserve_saves_no_payment()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency(), availability: 1);
        var tourist = await _scenario.Tourist();
        var payments = await _factory.WithContext(context => context.Payments.CountAsync());

        var response = await _scenario.ReserveOffer(tourist, offer, people: 2);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(payments, await _factory.WithContext(context => context.Payments.CountAsync()));
    }
}
