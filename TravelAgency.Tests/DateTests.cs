using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

[Collection(nameof(ApiCollection))]
public class DateTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public DateTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    [Fact]
    public async Task The_migration_keeps_the_instants_of_the_offers()
    {
        await using var context = await _factory.EmptyDatabase();
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync("20261214134444_MoneyDecimal");

        var start = new DateTimeOffset(2027, 1, 15, 10, 30, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2027, 1, 20, 12, 0, 0, TimeSpan.Zero);
        var id = Guid.NewGuid();
        // without the checks of the foreign keys: the offer is the only row
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            SET session_replication_role = replica;
            INSERT INTO "Offers" ("Id", "AgencyId", "Availability", "Reserved", "Currency", "Description",
                "Discriminator", "StartDate", "EndDate", "ImageId", "Name", "Price", "Type")
            VALUES ({id}, {Guid.NewGuid()}, 1, 0, 'USD', 'Description', 'Offer', {start.ToUnixTimeMilliseconds()},
                {end.ToUnixTimeMilliseconds()}, {Guid.NewGuid()}, 'Offer', 10, 0);
            """);

        await migrator.MigrateAsync();

        var dates = await context.Database.SqlQuery<OfferDates>(
            $"""SELECT "StartDate", "EndDate" FROM "Offers" WHERE "Id" = {id}""").SingleAsync();
        Assert.Equal(start, dates.StartDate);
        Assert.Equal(end, dates.EndDate);

        await context.Database.EnsureDeletedAsync();
    }

    private record OfferDates(DateTimeOffset StartDate, DateTimeOffset EndDate);

    [Fact]
    public async Task Dates_are_sent_and_filtered_in_iso_8601()
    {
        var agency = await _scenario.Agency();
        var start = new DateTimeOffset(2031, 3, 10, 9, 0, 0, TimeSpan.FromHours(-5));
        var name = Scenario.Unique("offer");

        var created = await _scenario.Client(agency).PostAsJsonAsync("HotelOffer", new HotelOfferRequest
        {
            Name = name, Availability = 1, Description = "Description", Price = 10, StartDate = start,
            EndDate = start.AddDays(3), ImageId = await _scenario.Image(), Facilities = [],
            HotelId = await _scenario.Hotel()
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var offers = await Scenario.Value(await _scenario.Client().GetAsync(
            $"HotelOffer?$select=startDate,endDate&$filter=name eq '{name}' and startDate ge 2031-03-10T14:00:00Z"));
        var offer = Assert.Single(offers.EnumerateArray());
        // the same instant, in UTC
        Assert.Equal("2031-03-10T14:00:00+00:00", offer.GetProperty("startDate").GetString());

        var later = await Scenario.Value(await _scenario.Client().GetAsync(
            $"HotelOffer?$select=id&$filter=name eq '{name}' and startDate gt 2031-03-10T14:00:00Z"));
        Assert.Empty(later.EnumerateArray());
    }

    [Fact]
    public async Task An_offer_that_already_started_cannot_be_created()
    {
        var agency = await _scenario.Agency();

        var response = await _scenario.Client(agency).PostAsJsonAsync("HotelOffer", new HotelOfferRequest
        {
            Name = Scenario.Unique("offer"), Availability = 1, Description = "Description", Price = 10,
            StartDate = Scenario.InDays(-1), EndDate = Scenario.InDays(5), ImageId = await _scenario.Image(),
            Facilities = [], HotelId = await _scenario.Hotel()
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Reserves_payments_and_agencies_know_when_they_were_created()
    {
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);

        var response = await _scenario.ReserveOffer(await _scenario.Tourist(), offer);

        var id = (await Scenario.Value(response)).GetProperty("id").GetGuid();
        var reserve = await _factory.WithContext(context =>
            context.ReserveTourists.Include(r => r.Payment).SingleAsync(r => r.Id == id));
        var agencyCreated = await _factory.WithContext(context =>
            context.Agencies.Where(a => a.Id == agency.AgencyId).Select(a => a.CreatedAt).SingleAsync());
        Assert.InRange(reserve.CreatedAt, before, DateTimeOffset.UtcNow);
        Assert.InRange(reserve.Payment.CreatedAt, before, DateTimeOffset.UtcNow);
        Assert.InRange(agencyCreated, before, DateTimeOffset.UtcNow);
    }
}
