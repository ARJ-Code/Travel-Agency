using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TravelAgency.Core;
using TravelAgency.Logic.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// The cart of a tourist: several offers and packages (of several agencies), the people of the trip once
// and assigned to each item, one payment; every item fits or none is reserved.
[Collection(nameof(ApiCollection))]
public class CheckoutTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public CheckoutTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    private static CheckoutPerson New() => new() { Identity = Scenario.Identity() };

    private Task<HttpResponseMessage> Checkout(Session tourist, CheckoutRequest request) =>
        _scenario.Client(tourist).PostAsJsonAsync("Checkout", request);

    private async Task<int> Reserved(Guid offer) =>
        await _factory.WithContext(c => c.Offers.Where(o => o.Id == offer).Select(o => o.Reserved).FirstAsync());

    [Fact]
    public async Task A_cart_of_two_agencies_is_reserved_and_paid_at_once()
    {
        var hotel = await _scenario.HotelOffer(await _scenario.Agency(), availability: 5, price: 100);
        var other = await _scenario.HotelOffer(await _scenario.Agency(), availability: 5, price: 40);
        var tourist = await _scenario.Tourist();

        var response = await Checkout(tourist, new CheckoutRequest
        {
            People = [New(), New(), New()],
            Items =
            [
                new CheckoutItem { Id = hotel, IsSingleOffer = true, People = [0, 1, 2] },
                new CheckoutItem { Id = other, IsSingleOffer = true, People = [0] }
            ]
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var value = await Scenario.Value(response);
        Assert.Equal(340m, value.GetProperty("amount").GetDecimal());
        Assert.Equal(ReserveStatus.PendingPayment, value.GetProperty("status").GetString());
        var ids = value.GetProperty("reserveIds").EnumerateArray().Select(x => x.GetGuid()).ToList();
        Assert.Equal(2, ids.Count);
        Assert.Equal(3, await Reserved(hotel));
        Assert.Equal(1, await Reserved(other));
        // one payment for both
        var paymentId = _scenario.Payments.IdFor(ids[0]);
        Assert.Equal(340m, _scenario.Payments.CreatedRequests[paymentId].Amount);

        _scenario.Payments.Succeed(paymentId);
        var confirmed = await _scenario.Client(tourist).PostAsync($"ReserveTourist/{ids[1]}/confirm", null);

        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        var reserves = await _factory.WithContext(c => c.ReserveTourists.Where(r => ids.Contains(r.Id))
            .Select(r => new { r.Id, r.Status, r.Price, r.Quantity }).ToListAsync());
        Assert.All(reserves, r => Assert.Equal(ReserveStatus.Confirmed, r.Status));
        Assert.Equal(300m, reserves.Single(r => r.Id == ids[0]).Price);
        Assert.Equal(40m, reserves.Single(r => r.Id == ids[1]).Price);
        // each agency gets its own sale in its balance
        var sales = await _factory.WithContext(c => c.LedgerEntries.Where(e => e.ReserveId != null && ids.Contains(e.ReserveId.Value))
            .Select(e => e.Amount).OrderBy(a => a).ToListAsync());
        Assert.Equal([40m, 300m], sales);
    }

    [Fact]
    public async Task If_one_item_does_not_fit_nothing_is_reserved()
    {
        var hotel = await _scenario.HotelOffer(await _scenario.Agency(), availability: 5);
        var full = await _scenario.HotelOffer(await _scenario.Agency(), availability: 1);

        var response = await Checkout(await _scenario.Tourist(), new CheckoutRequest
        {
            People = [New(), New()],
            Items =
            [
                new CheckoutItem { Id = hotel, IsSingleOffer = true, People = [0, 1] },
                new CheckoutItem { Id = full, IsSingleOffer = true, People = [0, 1] }
            ]
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await Reserved(hotel));
        Assert.Equal(0, await Reserved(full));
    }

    [Fact]
    public async Task Two_items_with_the_same_offer_take_their_places_together()
    {
        var agency = await _scenario.Agency();
        var hotel = await _scenario.HotelOffer(agency, availability: 3);
        var package = await _scenario.Package(agency, 10, hotel);

        var tooMany = await Checkout(await _scenario.Tourist(), new CheckoutRequest
        {
            People = [New(), New()],
            Items =
            [
                new CheckoutItem { Id = hotel, IsSingleOffer = true, People = [0, 1] },
                new CheckoutItem { Id = package, People = [0, 1] }
            ]
        });

        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Equal(0, await Reserved(hotel));
    }

    [Fact]
    public async Task Saved_travelers_are_reused_across_items()
    {
        var tourist = await _scenario.Tourist();
        var person = Scenario.Identity();
        var traveler = (await Scenario.Value(await _scenario.Client(tourist).PostAsJsonAsync("Traveler", person)))
            .GetProperty("id").GetGuid();
        var a = await _scenario.HotelOffer(await _scenario.Agency());
        var b = await _scenario.HotelOffer(await _scenario.Agency());

        var response = await Checkout(tourist, new CheckoutRequest
        {
            People = [new CheckoutPerson { TravelerId = traveler }],
            Items = [new CheckoutItem { Id = a, IsSingleOffer = true, People = [0] }, new CheckoutItem { Id = b, IsSingleOffer = true, People = [0] }]
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var ids = (await Scenario.Value(response)).GetProperty("reserveIds").EnumerateArray().Select(x => x.GetGuid()).ToList();
        var names = await _factory.WithContext(c => c.ReserveTourists.Where(r => ids.Contains(r.Id))
            .SelectMany(r => r.UserIdentities).Select(u => u.Name).ToListAsync());
        Assert.Equal([person.Name, person.Name], names);
        var foreign = await Checkout(await _scenario.Tourist(), new CheckoutRequest
        {
            People = [new CheckoutPerson { TravelerId = traveler }],
            Items = [new CheckoutItem { Id = a, IsSingleOffer = true, People = [0] }]
        });
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
    }

    [Fact]
    public async Task A_checkout_needs_valid_people_for_each_item()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var tourist = await _scenario.Tourist();

        var noPeople = await Checkout(tourist, new CheckoutRequest
        {
            People = [New()], Items = [new CheckoutItem { Id = offer, IsSingleOffer = true, People = [] }]
        });
        var outOfRange = await Checkout(tourist, new CheckoutRequest
        {
            People = [New()], Items = [new CheckoutItem { Id = offer, IsSingleOffer = true, People = [3] }]
        });
        var empty = await Checkout(tourist, new CheckoutRequest { People = [New()] });

        Assert.Equal(HttpStatusCode.BadRequest, noPeople.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, outOfRange.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Checkout(await _scenario.Agency(), new CheckoutRequest
        {
            People = [New()], Items = [new CheckoutItem { Id = offer, IsSingleOffer = true, People = [0] }]
        })).StatusCode);
    }

    [Fact]
    public async Task An_unpaid_checkout_expires_whole_and_one_item_is_refunded_alone()
    {
        var a = await _scenario.HotelOffer(await _scenario.Agency(), availability: 2, price: 100);
        var b = await _scenario.HotelOffer(await _scenario.Agency(), availability: 2, price: 50);
        var tourist = await _scenario.Tourist();
        CheckoutRequest Cart() => new()
        {
            People = [New()],
            Items = [new CheckoutItem { Id = a, IsSingleOffer = true, People = [0] }, new CheckoutItem { Id = b, IsSingleOffer = true, People = [0] }]
        };

        var unpaid = (await Scenario.Value(await Checkout(tourist, Cart()))).GetProperty("reserveIds")
            .EnumerateArray().Select(x => x.GetGuid()).ToList();
        await _factory.WithContext(async _ =>
        {
            using var scope = _factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IReserveTouristService>().ExpireDue(DateTimeOffset.UtcNow.AddMinutes(16));
        });
        Assert.Equal(0, await Reserved(a));
        Assert.Equal(0, await Reserved(b));

        var paid = (await Scenario.Value(await Checkout(tourist, Cart()))).GetProperty("reserveIds")
            .EnumerateArray().Select(x => x.GetGuid()).ToList();
        _scenario.Payments.Succeed(_scenario.Payments.IdFor(paid[0]));
        (await _scenario.Client(tourist).PostAsync($"ReserveTourist/{paid[0]}/confirm", null)).EnsureSuccessStatusCode();

        var cancel = await Scenario.Value(await _scenario.Client(tourist).PostAsJsonAsync($"ReserveTourist/{paid[1]}/cancel", new CancelReserveRequest()));

        Assert.Equal(50m, cancel.GetProperty("refundAmount").GetDecimal());
        Assert.Equal(PaymentStatus.PartiallyRefunded, cancel.GetProperty("paymentStatus").GetString());
        Assert.Equal(1, await Reserved(a));
        Assert.Equal(0, await Reserved(b));
        Assert.Contains(_scenario.Payments.Refunds, r => r.PaymentId == _scenario.Payments.IdFor(paid[0]) && r.Amount == 50);
    }
}
