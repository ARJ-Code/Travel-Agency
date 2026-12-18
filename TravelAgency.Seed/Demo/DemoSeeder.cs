using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TravelAgency.Core;
using TravelAgency.Core.Enums;
using TravelAgency.DataBase;
using TravelAgency.Domain;
using TravelAgency.Domain.Audit;
using TravelAgency.Domain.Offers;
using TravelAgency.Domain.Packages;
using TravelAgency.Domain.Payments;
using TravelAgency.Domain.Reactions;
using TravelAgency.Domain.Services;
using TravelAgency.Domain.Users;
using TravelAgency.Logic;

namespace TravelAgency.Seed.Demo;

// The demo data (#21): agencies in every state with their users, tourists, offers and packages over the
// last 12 months and the next 3 (dated editions republished every month, open offers that never age),
// and a year of counter and online sales with cancellations, refunds, fees, commissions and monthly
// settlements, so every dashboard and list has something to show.
//
// It writes the entities directly, with the rules of the services (prices, places, ledger, settlements),
// because the services stamp every row with the current time and a demo needs a past. Deterministic: a
// fixed random seed, every date relative to the day it runs. Idempotent: it does nothing if the demo
// agencies exist. It runs after the base seed, whose catalog it sells.
public class DemoSeeder
{
    // every demo user logs in with this password
    public const string Password = "demo1234";

    private const string Marker = "Summit Trails";
    private const string Currency = "USD";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly TravelAgencyContext _db;
    private readonly ILogger _logger;
    private readonly Random _random = new(2026);
    private readonly DateTimeOffset _now;
    private readonly DateTimeOffset _today;
    private readonly string _hash;

    private readonly List<AgencyFee> _fees = [];
    private readonly List<CommissionRate> _rates = [];
    private readonly List<DemoAgency> _agencies = [];
    private readonly List<Tourist> _tourists = [];
    private readonly Dictionary<Guid, List<UserIdentity>> _travelers = [];
    private readonly List<UserIdentity> _people = [];
    private readonly List<LedgerEntry> _ledger = [];
    private Tourist _demoTourist = null!;
    private List<Facility> _facilities = [];
    private List<string> _imageUrls = [];
    private int _document = 70_000_000;
    private int _paymentNumber;

    public DemoSeeder(TravelAgencyContext db, ILogger logger)
    {
        _db = db;
        _logger = logger;
        var now = DateTimeOffset.UtcNow;
        _now = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, TimeSpan.Zero);
        _today = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero);
        // one hash for every demo user: hashing is slow on purpose
        _hash = SecurityService.EncryptPassword(Password);
    }

    public async Task Execute()
    {
        if (await _db.Agencies.AnyAsync(a => a.Name == Marker))
        {
            _logger.LogInformation("The demo data already exists");
            return;
        }

        var started = DateTimeOffset.UtcNow;
        await using var transaction = await _db.Database.BeginTransactionAsync();

        _facilities = await _db.Facilities.Where(f => f.IsActive).OrderBy(f => f.Name).ToListAsync();
        _imageUrls = await _db.Images.OrderBy(i => i.Name).Select(i => i.Url).Take(10).ToListAsync();

        await Platform();
        AppUsers();
        People();
        Tourists();
        await Agencies();
        Sales();
        Settlements();
        Reactions();

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        _logger.LogInformation(
            "Demo data created in {Seconds:0.0} s: {Agencies} agencies, {Tourists} tourists, {Reserves} reserves, {Entries} ledger entries",
            (DateTimeOffset.UtcNow - started).TotalSeconds, _agencies.Count, _tourists.Count,
            _db.ChangeTracker.Entries<Reserve>().Count(), _ledger.Count);
    }

    // ---- the platform: registration fees and commissions with a history ----

    private async Task Platform()
    {
        _fees.AddRange(await _db.AgencyFees.AsNoTracking().ToListAsync());
        _rates.AddRange(await _db.CommissionRates.AsNoTracking().ToListAsync());

        AddFee(new AgencyFee(250, Currency) { Id = Guid.NewGuid(), From = _today.AddMonths(-14) });
        var fee = AddFee(new AgencyFee(300, Currency)
            { Id = Guid.NewGuid(), From = _today.AddMonths(-6), UserId = SecurityService.AdminId });
        Audit(AuditActions.AgencyFeeChanged, nameof(AgencyFee), fee.Id, fee.From, after: new { fee.Amount, fee.Currency });

        foreach (var (kind, rate) in new[] { (CommissionKinds.Online, 10m), (CommissionKinds.Counter, 3m) })
            AddRate(new CommissionRate(kind, rate) { Id = Guid.NewGuid(), From = _today.AddMonths(-14) });
        var from = _today.AddMonths(-5).AddHours(10);
        foreach (var (kind, rate) in new[] { (CommissionKinds.Online, 12m), (CommissionKinds.Counter, 4m) })
            AddRate(new CommissionRate(kind, rate) { Id = Guid.NewGuid(), From = from, UserId = SecurityService.AdminId });
        Audit(AuditActions.CommissionRatesChanged, nameof(CommissionRate), Guid.NewGuid(), from,
            after: new { online = 12, counter = 4 });
    }

    private AgencyFee AddFee(AgencyFee fee)
    {
        _db.AgencyFees.Add(fee);
        _fees.Add(fee);
        return fee;
    }

    private void AddRate(CommissionRate rate)
    {
        _db.CommissionRates.Add(rate);
        _rates.Add(rate);
    }

    private AgencyFee? FeeAt(DateTimeOffset moment) =>
        _fees.Where(f => f.From <= moment).MaxBy(f => f.From);

    // the commission of a kind at a moment, as LedgerService.Rate (the defaults of PlatformOptions before any)
    private decimal RateAt(string kind, DateTimeOffset moment) =>
        _rates.Where(r => r.Kind == kind && r.From <= moment).MaxBy(r => r.From)?.Rate
        ?? (kind == CommissionKinds.Online ? 10 : 3);

    // ---- users ----

    private void AppUsers()
    {
        _db.Users.Add(new User("Elena Support Ramirez", "support@travelagency.demo", _hash, Roles.EmployeeApp)
            { Id = Guid.NewGuid(), CreatedAt = _today.AddMonths(-13) });
    }

    private UserIdentity Identity(string name, string? nationality = null)
    {
        var identity = new UserIdentity(name, $"DM{++_document}",
            nationality ?? DemoNames.Nationalities[_random.Next(DemoNames.Nationalities.Length)]) { Id = Guid.NewGuid() };
        _db.UserIdentities.Add(identity);
        return identity;
    }

    // the people who travel with the tourists and buy at the counters
    private void People()
    {
        for (var i = 0; i < 160; i++) _people.Add(Identity(DemoNames.Person(_random)));
    }

    private void Tourists()
    {
        _demoTourist = Tourist("Sofia Garcia Torres", "tourist@travelagency.demo", _today.AddDays(-390), "MX");
        for (var i = 0; i < 44; i++)
        {
            var name = DemoNames.Person(_random);
            var email = $"{name.Split(' ')[0].ToLowerInvariant()}.{i + 1:00}@mail.demo";
            // more of them registered recently: the platform grows
            var days = (int)(390 * Math.Pow(_random.NextDouble(), 1.4));
            Tourist(name, email, _today.AddDays(-days).AddHours(_random.Next(8, 22)));
        }

        // some tourists saved the people they travel with (#39)
        foreach (var tourist in _tourists.Where((_, i) => i == 0 || i % 3 == 0))
        {
            var travelers = _people.OrderBy(_ => _random.Next()).Take(_random.Next(1, 4)).ToList();
            _travelers[tourist.Id] = travelers;
            foreach (var person in travelers)
                _db.Travelers.Add(new Traveler(tourist.Id, person.Name, person.IdentityDocument, person.NationalityCode)
                    { Id = Guid.NewGuid(), CreatedAt = tourist.CreatedAt.AddDays(_random.Next(1, 20)) });
        }
    }

    private Tourist Tourist(string name, string email, DateTimeOffset createdAt, string? nationality = null)
    {
        var identity = Identity(name, nationality);
        var tourist = new Tourist(name, email, _hash, identity.Id) { Id = Guid.NewGuid(), CreatedAt = createdAt };
        _db.Tourists.Add(tourist);
        _tourists.Add(tourist);
        return tourist;
    }

    private UserAgency AgencyUser(DemoAgency agency, string name, string email, string role, DateTimeOffset createdAt,
        int weight, DateTimeOffset? leftAt = null)
    {
        var user = new UserAgency(name, email, _hash, role, agency.Agency.Id)
            { Id = Guid.NewGuid(), CreatedAt = createdAt, IsActive = leftAt is null };
        _db.UserAgencies.Add(user);
        agency.Sellers.Add(new Seller(user, createdAt, leftAt, weight));
        if (leftAt is not null)
            Audit(AuditActions.Activation("User", false), "User", user.Id, leftAt.Value, agency.Agency.Id,
                agency.Sellers[0].User);
        return user;
    }

    // ---- agencies ----

    private async Task Agencies()
    {
        var hotels = await _db.Hotels.Include(h => h.TouristPlace).ThenInclude(p => p.City)
            .Where(h => h.IsActive).OrderBy(h => h.Name).ToListAsync();
        var excursions = await _db.Excursions.Include(e => e.Places).ThenInclude(p => p.City)
            .Where(e => e.IsActive).OrderBy(e => e.Name).ToListAsync();
        var flights = await _db.Flights.Include(f => f.Origin).Include(f => f.Destination)
            .Where(f => f.IsActive).OrderBy(f => f.Company).ThenBy(f => f.Destination.Name).ToListAsync();
        if (hotels.Count == 0 || excursions.Count == 0 || flights.Count == 0)
            throw new InvalidOperationException("The demo needs the catalog of the base seed");

        var catalog = new Catalog(hotels, excursions, flights);

        // the biggest, mostly online, with its own cancellation policy
        var summit = Agency(new Agency("Summit Trails", "1600 Larimer St, Denver, CO, USA")
        {
            LegalName = "Summit Trails LLC", TaxId = "US-84-1234567", CountryCode = "US", Phone = "+1 303 555 0142",
            ContactEmail = "hello@summittrails.demo", Website = "https://summittrails.demo",
            Description = "Mountain and canyon trips in the American West: lodges, hikes and flights from Denver.",
            CancellationPolicy = [new() { DaysBefore = 14, RefundPercent = 100 }, new() { DaysBefore = 3, RefundPercent = 50 }]
        }, _today.AddMonths(-13), ["Denver", "Flagstaff"], volume: 2.2, online: 0.7);
        Staff(summit, "summittrails", [("Angela Brooks", Roles.AdminAgency), ("Ryan Cooper", Roles.ManagerAgency),
            ("Maya Jensen", Roles.EmployeeAgency), ("Luis Navarro", Roles.EmployeeAgency), ("Kevin Price", Roles.EmployeeAgency)],
            leaverIndex: 4);

        var reef = Agency(new Agency("Reef & Savanna Tours", "Esplanade 54, Cairns, QLD, Australia")
        {
            LegalName = "Reef and Savanna Tours Pty Ltd", TaxId = "AU-51824753556", CountryCode = "AU",
            Phone = "+61 7 4000 1234", ContactEmail = "bookings@reefsavanna.demo", Website = "https://reefsavanna.demo",
            Description = "Diving on the Great Barrier Reef and safaris from Arusha."
        }, _today.AddMonths(-10), ["Cairns", "Arusha"], volume: 1.6, online: 0.6);
        Staff(reef, "reefsavanna", [("Olivia Hart", Roles.AdminAgency), ("Jack Wilson", Roles.ManagerAgency),
            ("Amara Mwangi", Roles.EmployeeAgency), ("Chloe Nguyen", Roles.EmployeeAgency)]);
        // it asked to be settled before the end of the month
        reef.Agency.SettlementRequestedAt = _now.AddDays(-2);

        // sells at its counters: it owes the platform its commissions
        var oldWorld = Agency(new Agency("Old World Journeys", "Via del Corso 120, Rome, Italy")
        {
            LegalName = "Old World Journeys S.r.l.", TaxId = "IT-12345678901", CountryCode = "IT",
            Phone = "+39 06 5555 0101", ContactEmail = "info@oldworld.demo", Website = "https://oldworld.demo",
            Description = "City breaks in Paris and Rome, sold in our offices since 1998."
        }, _today.AddMonths(-12), ["Paris", "Rome"], volume: 1.4, online: 0.02);
        Staff(oldWorld, "oldworld", [("Marco Bianchi", Roles.AdminAgency), ("Claire Dubois", Roles.ManagerAgency),
            ("Giulia Romano", Roles.EmployeeAgency), ("Pierre Lambert", Roles.EmployeeAgency)]);

        // sold for most of the year, then the app deactivated it
        var harbor = Agency(new Agency("Harbor Line Travel", "Calle Obispo 305, Havana, Cuba")
        {
            LegalName = "Harbor Line Travel S.A.", TaxId = "CU-40012345678", CountryCode = "CU", Phone = "+53 7 860 0303",
            ContactEmail = "contact@harborline.demo",
            Description = "Flights and hotels in Europe and the Rockies for Caribbean travelers."
        }, _today.AddMonths(-12).AddDays(-10), ["Rome", "Denver"], volume: 0.8, online: 0.4,
            salesUntil: _today.AddMonths(-3));
        Staff(harbor, "harborline", [("Ernesto Valdes", Roles.AdminAgency), ("Yanet Cruz", Roles.EmployeeAgency)]);
        harbor.Agency.IsActive = false;
        Audit(AuditActions.Activation(nameof(Agency), false), nameof(Agency), harbor.Agency.Id, _today.AddMonths(-3),
            harbor.Agency.Id);

        // approved, the fee not paid yet: it cannot sell
        var sunrise = Agency(new Agency("Sunrise Tours", "Av. George Washington 500, Santo Domingo, Dominican Republic")
        {
            LegalName = "Sunrise Tours SRL", TaxId = "DO-131234567", CountryCode = "DO", Phone = "+1 809 555 0177",
            ContactEmail = "hola@sunrisetours.demo", Description = "Beach and reef holidays."
        }, _today.AddDays(-12), ["Cairns"], volume: 0, online: 0, feePaid: false);
        Staff(sunrise, "sunrisetours", [("Carmen Polanco", Roles.AdminAgency)]);

        // waiting for the review
        var lagoon = Agency(new Agency("Blue Lagoon Voyages", "Laugavegur 22, Reykjavik, Iceland")
        {
            LegalName = "Blue Lagoon Voyages ehf.", TaxId = "IS-5501234560", CountryCode = "IS", Phone = "+354 555 0199",
            ContactEmail = "info@bluelagoon.demo", Description = "Northern lights and glacier tours."
        }, _today.AddDays(-3), [], volume: 0, online: 0, status: AgencyStatus.Pending);
        Staff(lagoon, "bluelagoon", [("Freya Sigurdardottir", Roles.AdminAgency)]);

        // rejected: it can send new documents
        var atlas = Agency(new Agency("Atlas Getaways", "Boulevard Mohammed V 88, Casablanca, Morocco")
        {
            LegalName = "Atlas Getaways SARL", TaxId = "MA-000000", CountryCode = "MA", Phone = "+212 522 555 010",
            ContactEmail = "contact@atlas.demo", Description = "Desert and mountain trips."
        }, _today.AddDays(-25), [], volume: 0, online: 0, status: AgencyStatus.Rejected);
        Staff(atlas, "atlasgetaways", [("Youssef Benali", Roles.AdminAgency)]);
        atlas.Agency.RejectionReason = "The tax id does not match the registration certificate";
        Audit(AuditActions.AgencyRejected, nameof(Agency), atlas.Agency.Id, atlas.Agency.ReviewedAt!.Value,
            atlas.Agency.Id, after: new { atlas.Agency.RejectionReason });

        PayoutAccount(summit, summit.Agency.LegalName, "Wells Fargo", "US-121000248-4402", verified: true);
        PayoutAccount(reef, reef.Agency.LegalName, "Commonwealth Bank", "AU-062000-12345678", verified: true);
        PayoutAccount(harbor, harbor.Agency.LegalName, "Banco Metropolitano", "CU-0598-7654-3210", verified: true);
        // the holder is not the legal name: the app has to verify it before paying
        PayoutAccount(oldWorld, "Marco Bianchi", "Intesa Sanpaolo", "IT60X0542811101000000123456", verified: false);

        foreach (var agency in _agencies.Where(a => a.Volume > 0)) Offers(agency, catalog);
        // an approved agency prepares its catalog while it pays its fee
        Offers(sunrise, catalog, catalogOnly: true);
    }

    private DemoAgency Agency(Agency agency, DateTimeOffset createdAt, string[] cities, double volume, double online,
        string status = AgencyStatus.Approved, bool feePaid = true, DateTimeOffset? salesUntil = null)
    {
        agency.Id = Guid.NewGuid();
        agency.CreatedAt = createdAt.AddHours(9);
        agency.Status = status;
        var fee = FeeAt(agency.CreatedAt);
        agency.RegistrationFee = fee?.Amount;
        agency.Currency = fee?.Currency;
        _db.Agencies.Add(agency);

        // the documents of the review (#4)
        foreach (var (type, i) in new[] { AgencyDocumentTypes.License, AgencyDocumentTypes.RegistrationCertificate }
                     .Select((t, i) => (t, i)))
            _db.AgencyDocuments.Add(new AgencyDocument(type, $"{type}.jpg",
                    _imageUrls.Count > 0 ? _imageUrls[(_agencies.Count + i) % _imageUrls.Count] : "https://example.com/document.jpg")
                { Id = Guid.NewGuid(), AgencyId = agency.Id, CreatedAt = agency.CreatedAt.AddMinutes(-10) });

        var demo = new DemoAgency(agency, cities, volume, online);
        _agencies.Add(demo);
        if (status == AgencyStatus.Pending) return demo;

        agency.ReviewedById = SecurityService.AdminId;
        agency.ReviewedAt = agency.CreatedAt.AddDays(2);
        if (status == AgencyStatus.Rejected) return demo;

        Audit(AuditActions.AgencyApproved, nameof(Agency), agency.Id, agency.ReviewedAt.Value, agency.Id);
        var paidAt = agency.ReviewedAt.Value.AddDays(1);
        if (feePaid && agency.RegistrationFee > 0)
        {
            agency.FeePaidAt = paidAt;
            _db.AgencyFeePayments.Add(new AgencyFeePayment(agency.Id, agency.RegistrationFee.Value, agency.Currency!,
                $"pi_demo_fee_{agency.Id:N}")
            {
                Id = Guid.NewGuid(), Status = PaymentStatus.Completed, CreatedAt = paidAt.AddMinutes(-3), PaidAt = paidAt
            });
        }

        demo.SalesFrom = paidAt.AddDays(1);
        demo.SalesUntil = salesUntil ?? _now;
        return demo;
    }

    // the users of an agency: the first is its admin; leaverIndex left the agency halfway through the year
    private void Staff(DemoAgency agency, string domain, (string Name, string Role)[] users, int? leaverIndex = null)
    {
        for (var i = 0; i < users.Length; i++)
        {
            var (name, role) = users[i];
            var email = i == 0 ? $"admin@{domain}.demo" : $"{name.Split(' ')[0].ToLowerInvariant()}@{domain}.demo";
            var createdAt = agency.Agency.CreatedAt.AddDays(i == 0 ? 0 : 3 + i * 9);
            var weight = role switch { Roles.EmployeeAgency => 5, Roles.ManagerAgency => 2, _ => 1 };
            AgencyUser(agency, name, email, role, createdAt, weight,
                i == leaverIndex ? _today.AddMonths(-5).AddDays(4) : null);
        }
    }

    private void PayoutAccount(DemoAgency agency, string holder, string bank, string number, bool verified)
    {
        var account = new AgencyPayoutAccount(agency.Agency.Id, holder, bank, number, Currency)
        {
            Verified = verified, VerifiedById = verified ? SecurityService.AdminId : null,
            UpdatedAt = agency.SalesFrom.AddDays(-1)
        };
        _db.AgencyPayoutAccounts.Add(account);
        agency.Payout = account;
        if (verified)
            Audit(AuditActions.PayoutAccountVerified, nameof(AgencyPayoutAccount), agency.Agency.Id,
                account.UpdatedAt.AddHours(5), agency.Agency.Id);
    }

    // ---- offers and packages ----

    private sealed record Catalog(List<Hotel> Hotels, List<Excursion> Excursions, List<Flight> Flights);

    private void Offers(DemoAgency agency, Catalog catalog, bool catalogOnly = false)
    {
        var hotels = catalog.Hotels.Where(h => agency.Cities.Contains(h.TouristPlace.City.Name)).Take(3).ToList();
        var excursions = catalog.Excursions
            .Where(e => e.Places.Any(p => agency.Cities.Contains(p.City.Name))).Take(3).ToList();
        var flights = catalog.Flights.Where(f => agency.Cities.Contains(f.Destination.Name)).Take(2).ToList();
        if (hotels.Count == 0) hotels = catalog.Hotels.Skip(_agencies.IndexOf(agency) * 2).Take(2).ToList();
        if (excursions.Count == 0) excursions = catalog.Excursions.Skip(_agencies.IndexOf(agency) * 2).Take(2).ToList();
        if (flights.Count == 0) flights = catalog.Flights.Skip(_agencies.IndexOf(agency)).Take(1).ToList();

        // open offers (#22): without dates, they are sold all year and the demo does not age
        var openHotels = hotels.Select(h => Single(agency, new HotelOffer($"{h.Name}: flexible stay",
            Availability(450, 700), $"A night at {h.Name}, any date you choose.", Price(90, 60 * (int)h.Category + 120),
            null, null, agency.Agency.Id, h.Id, h.ImageId), FacilityType.Hotel, weight: 3)).ToList();
        if (catalogOnly) return;

        var openExcursions = excursions.Select(e => Single(agency, new ExcursionOffer(e.Name, Availability(400, 650),
            $"{e.Name}. Choose the day of the tour.", Price(60, 240), null, null, agency.Agency.Id, e.Id, e.ImageId),
            FacilityType.Excursion, weight: 3)).ToList();

        // packages of open offers, with a discount
        for (var i = 0; i < Math.Min(2, openExcursions.Count); i++)
        {
            var hotel = openHotels[i % openHotels.Count];
            Bundle(agency, $"{agency.Cities.ElementAtOrDefault(i) ?? "City"} escape: {openExcursions[i].Name}",
                "A flexible stay with a guided excursion.", 10, [hotel, openExcursions[i]], null, null, weight: 4);
        }

        // a deal the agency stopped selling: an open excursion without packages
        if (openExcursions.Count > 2)
        {
            var stopped = openExcursions[2];
            stopped.IsActive = false;
            foreach (var item in agency.Items.Where(x => x.Offers.Contains(stopped)))
                item.Until = _today.AddDays(-45);
        }

        // dated editions republished every month (#9, #10): flights, and packages of a flight and a hotel
        var first = agency.SalesFrom;
        var last = agency.SalesUntil < _now ? agency.SalesUntil : _today.AddMonths(3);
        var month = new DateTimeOffset(first.Year, first.Month, 1, 0, 0, 0, TimeSpan.Zero);
        for (; month <= last; month = month.AddMonths(1))
        {
            foreach (var flight in flights)
            {
                var start = month.AddDays(_random.Next(2, 26)).AddHours(_random.Next(6, 21));
                if (start < first.AddDays(10) || start > last) continue;
                var end = start.AddMilliseconds(flight.Duration);
                var offer = Single(agency, new FlightOffer($"{flight.Company}: {flight.Origin.Name} to {flight.Destination.Name}",
                    Availability(50, 80), $"Round trip from {flight.Origin.Name} to {flight.Destination.Name}.",
                    Price(420, 980), start, end, agency.Agency.Id, flight.Id, flight.Destination.ImageId),
                    FacilityType.Flight, weight: 2, saleFrom: start.AddDays(-75));

                if (_random.NextDouble() < 0.7)
                    Bundle(agency, $"{flight.Destination.Name} getaway, {start:MMMM yyyy}",
                        $"The flight to {flight.Destination.Name} and a flexible stay.", 8,
                        [offer, openHotels[_random.Next(openHotels.Count)]], start.AddDays(-75), start, weight: 3);
            }

            // a week at the first hotel, every two months
            if (month.Month % 2 == 0 && hotels.Count > 0)
            {
                var start = month.AddDays(_random.Next(4, 20)).AddHours(15);
                if (start < first.AddDays(10) || start > last) continue;
                var hotel = hotels[0];
                Single(agency, new HotelOffer($"{hotel.Name}: 7 nights", Availability(30, 45),
                    $"A week at {hotel.Name} with breakfast.", Price(700, 1500), start, start.AddDays(7),
                    agency.Agency.Id, hotel.Id, hotel.ImageId), FacilityType.Hotel, weight: 2, saleFrom: start.AddDays(-90));
            }
        }
    }

    private int Availability(int min, int max) => _random.Next(min, max + 1);

    private decimal Price(int min, int max) => _random.Next(min, max + 1) - 0.01m;

    // an offer and the package that sells it alone, as OfferService
    private T Single<T>(DemoAgency agency, T offer, FacilityType facilities, int weight, DateTimeOffset? saleFrom = null)
        where T : Offer
    {
        offer.Id = Guid.NewGuid();
        offer.Currency = Currency;
        foreach (var facility in _facilities.Where(f => f.Type == facilities).OrderBy(_ => _random.Next()).Take(2))
            offer.Facilities.Add(facility);
        _db.Offers.Add(offer);

        var package = Package(offer.Name, offer.Description, 0, [offer]);
        package.IsSingleOffer = true;
        package.SingleOfferId = offer.Id;
        agency.Items.Add(new Item(package, [offer], saleFrom ?? agency.SalesFrom, offer.StartDate, weight));
        return offer;
    }

    private void Bundle(DemoAgency agency, string name, string description, decimal discount, List<Offer> offers,
        DateTimeOffset? saleFrom, DateTimeOffset? start, int weight)
    {
        var package = Package(name, description, discount, offers);
        agency.Items.Add(new Item(package, offers, saleFrom ?? agency.SalesFrom, start, weight));
    }

    private Package Package(string name, string description, decimal discount, List<Offer> offers)
    {
        var package = new Package(name, description, discount)
        {
            Id = Guid.NewGuid(),
            HotelOffers = offers.OfType<HotelOffer>().ToList(),
            FlightOffers = offers.OfType<FlightOffer>().ToList(),
            ExcursionOffers = offers.OfType<ExcursionOffer>().ToList(),
            Currency = Currency
        };
        package.Price = package.CalculatePrice();
        _db.Packages.Add(package);
        return package;
    }

    // ---- a year of sales ----

    // more trips in summer and December
    private static readonly double[] Season = [0.9, 0.85, 1.0, 1.05, 1.1, 1.3, 1.5, 1.45, 1.0, 0.95, 0.9, 1.35];

    private void Sales()
    {
        var first = _today.AddDays(-365);
        for (var day = first; day <= _today; day = day.AddDays(1))
        {
            var growth = 0.65 + 0.35 * (day - first).TotalDays / 365;
            var weekend = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 1.2 : 1;
            foreach (var agency in _agencies.Where(a => a.Volume > 0))
            {
                var count = Poisson(agency.Volume * Season[day.Month - 1] * growth * weekend);
                for (var i = 0; i < count; i++)
                {
                    var moment = day.AddMinutes(_random.Next(8 * 60, 21 * 60));
                    if (moment >= agency.SalesFrom && moment < agency.SalesUntil && moment < _now) Sell(agency, moment);
                }
            }
        }
    }

    private int Poisson(double lambda)
    {
        var limit = Math.Exp(-lambda);
        var k = 0;
        var p = 1.0;
        do
        {
            k++;
            p *= _random.NextDouble();
        } while (p > limit);

        return k - 1;
    }

    private void Sell(DemoAgency agency, DateTimeOffset moment)
    {
        var item = Pick(agency.Items, moment);
        if (item is null) return;

        var quantity = _random.NextDouble() switch { < 0.3 => 1, < 0.7 => 2, < 0.85 => 3, _ => 4 };
        quantity = Math.Min(quantity, Free(item));

        var tourist = _random.NextDouble() < agency.Online ? PickTourist(moment) : null;
        if (tourist is null)
        {
            Counter(agency, item, moment, quantity);
            return;
        }

        var people = new List<UserIdentity> { _db.UserIdentities.Local.First(u => u.Id == tourist.UserIdentityId) };
        people.AddRange(Companions(tourist, people[0], quantity - 1));

        // a few tourists never pay: the reserve expires and gives its places back
        if (_random.NextDouble() < 0.04)
        {
            var unpaid = OnlinePayment(people[0], moment, paid: false);
            var expired = new ReserveTourist(item.Package.Id, tourist.Id, unpaid.Id, quantity)
                { Status = ReserveStatus.Expired, ExpiresAt = moment.AddMinutes(15) };
            Fill(agency, expired, item, unpaid, moment, people, takePlaces: false);
            return;
        }

        var payment = OnlinePayment(people[0], moment, paid: true);
        var reserve = new ReserveTourist(item.Package.Id, tourist.Id, payment.Id, quantity);
        Fill(agency, reserve, item, payment, moment, people);
        Afterwards(agency, reserve, payment, tourist.Id);

        // a cart: a second package for the same people in the same payment
        if (_random.NextDouble() < 0.12)
        {
            var second = Pick(agency.Items.Where(x => x != item).ToList(), moment);
            if (second is null || Free(second) < quantity) return;
            var other = new ReserveTourist(second.Package.Id, tourist.Id, payment.Id, quantity);
            Fill(agency, other, second, payment, moment, people);
            Afterwards(agency, other, payment, tourist.Id);
        }
    }

    private void Counter(DemoAgency agency, Item item, DateTimeOffset moment, int quantity)
    {
        var seller = PickSeller(agency, moment);
        if (seller is null) return;

        var buyer = _people[_random.Next(_people.Count)];
        var people = new List<UserIdentity> { buyer };
        people.AddRange(_people.Where(p => p != buyer).OrderBy(_ => _random.Next()).Take(quantity - 1));

        var payment = new PaymentTicket(buyer.Id, 0, Currency) { Id = Guid.NewGuid(), CreatedAt = moment, PaidAt = moment };
        _db.PaymentTickets.Add(payment);
        var reserve = new ReserveTicket(item.Package.Id, seller.Id, payment.Id, quantity);
        Fill(agency, reserve, item, payment, moment, people);
        Afterwards(agency, reserve, payment, seller.Id);
    }

    private PaymentOnline OnlinePayment(UserIdentity payer, DateTimeOffset moment, bool paid)
    {
        var payment = new PaymentOnline(payer.Id, 0, Currency)
        {
            Id = Guid.NewGuid(), CreatedAt = moment, ProviderPaymentId = $"pi_demo_{++_paymentNumber:D6}",
            Status = paid ? PaymentStatus.Completed : PaymentStatus.Cancelled,
            PaidAt = paid ? moment.AddMinutes(2) : null
        };
        _db.PaymentsOnline.Add(payment);
        return payment;
    }

    // the reserve as ReserveService makes it: the price of the package for every person, the date of the
    // trip for a package without dates, the cancellation policy of the agency, its places and the ledger
    private void Fill(DemoAgency agency, Reserve reserve, Item item, Payment payment, DateTimeOffset moment,
        List<UserIdentity> people, bool takePlaces = true)
    {
        reserve.Id = Guid.NewGuid();
        reserve.CreatedAt = moment;
        reserve.Price = item.Package.Price * reserve.Quantity;
        reserve.TravelDate = item.Start is null
            ? new DateTimeOffset(moment.UtcDateTime.Date, TimeSpan.Zero).AddDays(_random.Next(7, 90))
            : null;
        reserve.StartsAt = reserve.TravelDate ?? item.Start;
        reserve.CancellationPolicy = agency.Agency.CancellationPolicy ?? CancellationPolicy.Default();
        reserve.UserIdentities = people.ToList();
        foreach (var offer in item.Offers) reserve.Offers.Add(offer);
        _db.Reserves.Add(reserve);

        payment.Price += reserve.Price;
        if (!takePlaces) return;

        foreach (var offer in item.Offers) offer.Reserved += reserve.Quantity;
        var online = payment is PaymentOnline;
        var rate = RateAt(online ? CommissionKinds.Online : CommissionKinds.Counter, moment);
        var commission = Money.Round(reserve.Price * rate / 100);
        AddEntry(new LedgerEntry(agency.Agency.Id, online ? LedgerEntryTypes.OnlineSale : LedgerEntryTypes.CounterSale,
            reserve.Price, rate, commission, online ? reserve.Price - commission : -commission, Currency)
        {
            ReserveId = reserve.Id, CreatedAt = moment
        });
    }

    // some reserves are cancelled (with the refund of the policy, #15); most trips that started were checked
    // in at the agency (#18)
    private void Afterwards(DemoAgency agency, Reserve reserve, Payment payment, Guid userId)
    {
        if (_random.NextDouble() < 0.07)
        {
            var at = reserve.CreatedAt.AddHours(_random.Next(2, 40 * 24));
            if (at < _now && (reserve.StartsAt is null || at < reserve.StartsAt))
            {
                Cancel(agency, reserve, payment, userId, at);
                return;
            }
        }

        if (reserve.StartsAt < _now && _random.NextDouble() < 0.8)
            reserve.CheckedInAt = reserve.StartsAt.Value.AddMinutes(-_random.Next(30, 180));
    }

    private void Cancel(DemoAgency agency, Reserve reserve, Payment payment, Guid userId, DateTimeOffset at)
    {
        var percent = reserve.StartsAt is null ? 100 : CancellationPolicy.RefundPercent(reserve.CancellationPolicy, reserve.StartsAt.Value, at);
        var refund = Math.Min(Money.Round(reserve.Price * percent / 100), payment.Price - payment.RefundedAmount);

        reserve.Status = ReserveStatus.Cancelled;
        reserve.CancelledAt = at;
        reserve.CancelledById = userId;
        reserve.RefundAmount = refund;
        foreach (var offer in reserve.Offers) offer.Reserved -= reserve.Quantity;
        if (refund <= 0) return;

        payment.RefundedAmount += refund;
        payment.Status = payment.RefundedAmount >= payment.Price ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded;

        // as LedgerService.Cancelled: the commission of the part refunded, at the rate of the sale
        var sale = _ledger.First(e => e.ReserveId == reserve.Id);
        var commission = Money.Round(refund * sale.CommissionRate / 100);
        AddEntry(new LedgerEntry(agency.Agency.Id, LedgerEntryTypes.Refund, refund, sale.CommissionRate, -commission,
            sale.Type == LedgerEntryTypes.OnlineSale ? -(refund - commission) : commission, Currency)
        {
            ReserveId = reserve.Id, SaleType = sale.Type, CreatedAt = at
        });
    }

    private void AddEntry(LedgerEntry entry)
    {
        entry.Id = Guid.NewGuid();
        _db.LedgerEntries.Add(entry);
        _ledger.Add(entry);
    }

    private static int Free(Item item) => item.Offers.Min(o => o.Availability - o.Reserved);

    private Item? Pick(List<Item> items, DateTimeOffset moment)
    {
        var open = items.Where(i => i.From <= moment && (i.Until is null || moment < i.Until) &&
                                    (i.Start is null || i.Start > moment.AddDays(1)) && Free(i) > 0).ToList();
        if (open.Count == 0) return null;

        var ticket = _random.Next(open.Sum(i => i.Weight));
        foreach (var item in open)
        {
            ticket -= item.Weight;
            if (ticket < 0) return item;
        }

        return open[^1];
    }

    private Tourist? PickTourist(DateTimeOffset moment)
    {
        // the demo tourist is a frequent traveler
        if (_random.NextDouble() < 0.1) return _demoTourist;
        var registered = _tourists.Where(t => t.CreatedAt < moment).ToList();
        return registered.Count == 0 ? null : registered[_random.Next(registered.Count)];
    }

    private IEnumerable<UserIdentity> Companions(Tourist tourist, UserIdentity payer, int count)
    {
        var saved = _travelers.GetValueOrDefault(tourist.Id) ?? [];
        return saved.Concat(_people.OrderBy(_ => _random.Next()).Take(count + 1))
            .Where(p => p != payer).Distinct().Take(count);
    }

    private UserAgency? PickSeller(DemoAgency agency, DateTimeOffset moment)
    {
        var sellers = agency.Sellers.Where(s => s.From <= moment && (s.Until is null || moment < s.Until)).ToList();
        if (sellers.Count == 0) return null;

        var ticket = _random.Next(sellers.Sum(s => s.Weight));
        foreach (var seller in sellers)
        {
            ticket -= seller.Weight;
            if (ticket < 0) return seller.User;
        }

        return sellers[^1].User;
    }

    // ---- monthly settlements (#16), as SettlementService.SettleDue ----

    private void Settlements()
    {
        var thisMonth = new DateTimeOffset(_today.Year, _today.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var reference = 0;
        foreach (var agency in _agencies)
        {
            var entries = _ledger.Where(e => e.AgencyId == agency.Agency.Id).ToList();
            if (entries.Count == 0) continue;

            var firstEntry = entries.Min(e => e.CreatedAt);
            for (var month = new DateTimeOffset(firstEntry.Year, firstEntry.Month, 1, 0, 0, 0, TimeSpan.Zero);
                 month < thisMonth; month = month.AddMonths(1))
            {
                var until = month.AddMonths(1);
                var group = entries.Where(e => e.SettlementId is null && e.CreatedAt < until).ToList();
                if (group.Count == 0) continue;

                var amount = group.Sum(e => e.Net);
                var createdAt = until.AddHours(1);
                var latest = until == thisMonth;
                var account = agency.Payout is { Verified: true } ? agency.Payout : null;
                var settlement = new Settlement(agency.Agency.Id, amount, Currency, until)
                {
                    Id = Guid.NewGuid(), CreatedAt = createdAt,
                    Status = amount switch
                    {
                        > 0 => SettlementStatus.PayoutPending,
                        < 0 => SettlementStatus.ChargePending,
                        _ => SettlementStatus.Closed
                    },
                    DueAt = amount < 0 ? createdAt.AddDays(15) : null,
                    PayoutHolder = amount > 0 ? account?.Holder : null,
                    PayoutBank = amount > 0 ? account?.Bank : null,
                    PayoutAccountNumber = amount > 0 ? account?.AccountNumber : null
                };
                foreach (var entry in group) entry.SettlementId = settlement.Id;

                // the older ones are paid; the last one is still open
                if (amount > 0 && account is not null && !latest)
                {
                    settlement.Status = SettlementStatus.Paid;
                    settlement.PaidAt = createdAt.AddDays(_random.Next(2, 6));
                    settlement.PaidById = SecurityService.AdminId;
                    settlement.TransferReference = $"TRF-{until:yyyyMM}-{++reference:D4}";
                    Audit(AuditActions.SettlementPaid, nameof(Settlement), settlement.Id, settlement.PaidAt.Value,
                        agency.Agency.Id, after: new { settlement.Amount, settlement.Currency, settlement.TransferReference });
                }
                else if (amount < 0 && !latest)
                {
                    settlement.Status = SettlementStatus.Paid;
                    settlement.PaidAt = createdAt.AddDays(_random.Next(1, 12));
                    settlement.ProviderPaymentId = $"pi_demo_settlement_{settlement.Id:N}";
                }
                else if (amount < 0)
                {
                    // still in time to pay it, so the agency keeps selling in the demo
                    var due = createdAt.AddDays(15);
                    settlement.DueAt = due > _now.AddDays(7) ? due : _now.AddDays(7);
                }

                _db.Settlements.Add(settlement);
            }
        }
    }

    // ---- reactions (likes) of the tourists to the open offers ----

    private void Reactions()
    {
        var offers = _agencies.SelectMany(a => a.Items).SelectMany(i => i.Offers)
            .Where(o => o.StartDate is null && o.IsActive).Distinct().ToList();
        if (offers.Count == 0) return;

        foreach (var tourist in _tourists)
        foreach (var offer in offers.OrderBy(_ => _random.Next()).Take(_random.Next(0, 5)))
            _db.Reactions.Add(new Reaction(_random.NextDouble() < 0.8 ? ReactionState.Like : ReactionState.Dislike,
                tourist.Id, offer.Id) { Id = Guid.NewGuid() });
    }

    // ---- audit log (#19) ----

    private void Audit(string action, string targetType, Guid targetId, DateTimeOffset at, Guid? agencyId = null,
        UserAgency? by = null, object? after = null)
    {
        _db.AuditEntries.Add(new AuditEntry(by?.Id ?? SecurityService.AdminId, by?.Role ?? Roles.AdminApp, action,
            targetType, targetId)
        {
            Id = Guid.NewGuid(), CreatedAt = at, AgencyId = agencyId,
            Data = after is null ? null : JsonSerializer.Serialize(new { before = (object?)null, after }, Json)
        });
    }

    private sealed record Seller(UserAgency User, DateTimeOffset From, DateTimeOffset? Until, int Weight);

    // a package on sale: from when, until when (the sale of a deactivated offer), when it starts (null: open)
    private sealed class Item(Package package, List<Offer> offers, DateTimeOffset from, DateTimeOffset? start, int weight)
    {
        public Package Package { get; } = package;
        public List<Offer> Offers { get; } = offers;
        public DateTimeOffset From { get; } = from;
        public DateTimeOffset? Until { get; set; }
        public DateTimeOffset? Start { get; } = start;
        public int Weight { get; } = weight;
    }

    private sealed class DemoAgency(Agency agency, string[] cities, double volume, double online)
    {
        public Agency Agency { get; } = agency;
        public string[] Cities { get; } = cities;
        // reserves per day on average, and the share of them sold online
        public double Volume { get; } = volume;
        public double Online { get; } = online;
        public DateTimeOffset SalesFrom { get; set; }
        public DateTimeOffset SalesUntil { get; set; }
        public AgencyPayoutAccount? Payout { get; set; }
        public List<Seller> Sellers { get; } = [];
        public List<Item> Items { get; } = [];
    }
}
