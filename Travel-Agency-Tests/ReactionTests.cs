using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Travel_Agency_Core.Enums;
using Travel_Agency_Logic.Request;
using Travel_Agency_Tests.Infrastructure;

namespace Travel_Agency_Tests;

[Collection(nameof(ApiCollection))]
public class ReactionTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public ReactionTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    private async Task<Guid> React(Session tourist, Guid offer, ReactionState state = ReactionState.Like)
    {
        var response = await _scenario.Client(tourist).PostAsJsonAsync("Reaction",
            new ReactionRequest { OfferId = offer, ReactionState = state });
        response.EnsureSuccessStatusCode();
        return (await Scenario.Value(response)).GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task The_tourist_of_a_reaction_is_the_user_of_the_token()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var tourist = await _scenario.Tourist();
        var other = await _scenario.Tourist();

        // a client that still sends touristId cannot react in the name of another tourist
        var response = await _scenario.Client(tourist).PostAsJsonAsync("Reaction",
            new { offerId = offer, reactionState = ReactionState.Like, touristId = other.Id });

        response.EnsureSuccessStatusCode();
        var id = (await Scenario.Value(response)).GetProperty("id").GetGuid();
        var touristId = await _factory.WithContext(context =>
            context.Reactions.Where(r => r.Id == id).Select(r => r.TouristId).SingleAsync());
        Assert.Equal(tourist.Id, touristId);
    }

    [Fact]
    public async Task A_second_reaction_to_the_same_offer_is_a_conflict()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var tourist = await _scenario.Tourist();
        await React(tourist, offer);

        var response = await _scenario.Client(tourist).PostAsJsonAsync("Reaction",
            new ReactionRequest { OfferId = offer, ReactionState = ReactionState.Dislike });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task A_tourist_changes_their_own_reaction()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var tourist = await _scenario.Tourist();
        var id = await React(tourist, offer);

        var response = await _scenario.Client(tourist).PutAsJsonAsync($"Reaction/{id}",
            new ReactionRequest { OfferId = offer, ReactionState = ReactionState.Dislike });

        Assert.True(response.IsSuccessStatusCode);
        var state = await _factory.WithContext(context =>
            context.Reactions.Where(r => r.Id == id).Select(r => r.ReactionState).SingleAsync());
        Assert.Equal(ReactionState.Dislike, state);
    }

    [Fact]
    public async Task A_tourist_cannot_change_the_reaction_of_another()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var id = await React(await _scenario.Tourist(), offer);
        var other = await _scenario.Tourist();

        var response = await _scenario.Client(other).PutAsJsonAsync($"Reaction/{id}",
            new ReactionRequest { OfferId = offer, ReactionState = ReactionState.Dislike });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var state = await _factory.WithContext(context =>
            context.Reactions.Where(r => r.Id == id).Select(r => r.ReactionState).SingleAsync());
        Assert.Equal(ReactionState.Like, state);
    }

    [Fact]
    public async Task A_tourist_cannot_delete_the_reaction_of_another()
    {
        var offer = await _scenario.HotelOffer(await _scenario.Agency());
        var id = await React(await _scenario.Tourist(), offer);
        var other = await _scenario.Tourist();

        var response = await _scenario.Client(other).DeleteAsync($"Reaction/{id}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(await _factory.WithContext(context => context.Reactions.AnyAsync(r => r.Id == id)));
    }

    [Fact]
    public async Task Updating_a_missing_reaction_is_not_found()
    {
        var tourist = await _scenario.Tourist();

        var response = await _scenario.Client(tourist).PutAsJsonAsync($"Reaction/{Guid.NewGuid()}",
            new ReactionRequest { OfferId = Guid.NewGuid(), ReactionState = ReactionState.Like });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
