using Microsoft.EntityFrameworkCore;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using TravelAgency.Core.Enums;
using TravelAgency.Domain;
using TravelAgency.Domain.Images;
using TravelAgency.Domain.Services;
using TravelAgency.Logic.Payments;
using TravelAgency.Logic.Request;

namespace TravelAgency.Tests.Infrastructure;

public record Session(Guid Id, string Token, Guid? AgencyId = null);

// Builds the data of a test through the API (users, offers, reserves) and the database (the
// services that the app admin manages). Every name is unique, so tests can share the database.
public class Scenario
{
    private readonly ApiFactory _factory;

    public Scenario(ApiFactory factory)
    {
        _factory = factory;
    }

    public static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}";

    public static DateTimeOffset InDays(int days) => DateTimeOffset.UtcNow.AddDays(days);

    public FakePaymentGateway Payments => _factory.Payments;

    // an event of Stripe signed like Stripe does (or at another time, to test old ones)
    public Task<HttpResponseMessage> StripeEvent(string payload, DateTimeOffset? at = null,
        string secret = ApiFactory.WebhookSecret)
    {
        var timestamp = (at ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        var content = new StringContent(payload, System.Text.Encoding.UTF8, "application/json");
        content.Headers.Add(StripeWebhook.SignatureHeader,
            $"t={timestamp},v1={StripeWebhook.Sign(payload, timestamp, secret)}");
        return Client().PostAsync("webhooks/stripe", content);
    }

    // the tourist pays a reserve just created (the response of POST /ReserveTourist) in Stripe.js and
    // confirms it; the response of the confirmation
    public async Task<HttpResponseMessage> PayReserve(Session tourist, HttpResponseMessage created)
    {
        created.EnsureSuccessStatusCode();
        var id = (await Value(created)).GetProperty("id").GetGuid();
        Payments.Succeed(Payments.IdFor(id));
        return await Client(tourist).PostAsync($"ReserveTourist/{id}/confirm", null);
    }

    // the payload of an event of a PaymentIntent of Stripe
    public static string PaymentIntentEvent(string type, string paymentId, string purpose, Guid reference,
        string? eventId = null) => JsonSerializer.Serialize(new
    {
        id = eventId ?? $"evt_{Guid.NewGuid():N}",
        type,
        data = new
        {
            @object = new
            {
                id = paymentId, @object = "payment_intent", amount = 1000, currency = "usd",
                metadata = new { purpose, reference = reference.ToString() }
            }
        }
    });

    public HttpClient Client(Session? session = null) => Client(session?.Token);

    public HttpClient Client(string? token)
    {
        var client = _factory.CreateClient();
        if (token is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    // the body of a successful response: the value itself, without an envelope (it can be read again)
    public static async Task<JsonElement> Value(HttpResponseMessage response)
    {
        await response.Content.LoadIntoBufferAsync();
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    public static UserIdentityRequest Identity() => new()
    {
        Name = Unique("person"), IdentityDocument = Unique("document"), NationalityCode = "CU"
    };

    public async Task<Session> Tourist()
    {
        var response = await Client().PostAsJsonAsync("auth/register/tourist", new RegisterTouristRequest
        {
            Email = $"{Unique("tourist")}@tests.com", Password = "password", Name = "Tourist",
            UserIdentity = Identity()
        });
        response.EnsureSuccessStatusCode();
        var value = await Value(response);

        return new Session(value.GetProperty("id").GetGuid(), value.GetProperty("token").GetString()!);
    }

    // a registration of an agency with a complete profile; the admin's email is the contact email too
    public static RegisterAgencyRequest AgencyRequest(List<Guid>? documentIds = null)
    {
        var email = $"{Unique("agency")}@tests.com";
        return new RegisterAgencyRequest
        {
            Email = email, Password = "password", Name = "Admin", NameAgency = Unique("agency"),
            LegalName = "Agency S.A.", TaxId = Unique("tax")[..30], CountryCode = "CU", Address = "Address",
            Phone = "+53 7 123 4567", ContactEmail = email, Website = "https://agency.tests.com",
            Description = "Description", DocumentIds = documentIds
        };
    }

    // a new agency, pending approval: its id
    public async Task<Guid> PendingAgency(RegisterAgencyRequest? request = null) =>
        (await RegisteredAgency(request)).AgencyId!.Value;

    // the admin of a new agency, pending approval, with the session that the registration answers
    public async Task<Session> RegisteredAgency(RegisterAgencyRequest? request = null)
    {
        var response = await Client().PostAsJsonAsync("auth/register/agency", request ?? AgencyRequest());
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        var value = await Value(response);
        return new Session(value.GetProperty("id").GetGuid(), value.GetProperty("token").GetString()!,
            value.GetProperty("agencyId").GetGuid());
    }

    // the admin of a new agency, approved by the admin of the app, logged in
    public async Task<Session> Agency()
    {
        var request = AgencyRequest();
        var agencyId = await PendingAgency(request);
        (await Client(await AppAdmin()).PostAsync($"AdminAgency/{agencyId}/approve", null)).EnsureSuccessStatusCode();

        var session = await Login(request.Email, request.Password) with { AgencyId = agencyId };
        await PayFee(session);
        return session;
    }

    // an approved agency pays its registration fee in Stripe.js, if it has one (#8)
    public async Task PayFee(Session agencyAdmin)
    {
        var payment = await Client(agencyAdmin).PostAsync("Agency/me/fee/payment", null);
        if (payment.StatusCode == System.Net.HttpStatusCode.Conflict) return;
        payment.EnsureSuccessStatusCode();

        Payments.Succeed(Payments.IdFor(await FeePaymentId(agencyAdmin.AgencyId!.Value)));
        (await Client(agencyAdmin).PostAsync("Agency/me/fee/confirm", null)).EnsureSuccessStatusCode();
    }

    // the last payment of the fee of an agency
    public Task<Guid> FeePaymentId(Guid agencyId) => _factory.WithContext(c => c.AgencyFeePayments
        .Where(p => p.AgencyId == agencyId).OrderByDescending(p => p.CreatedAt).Select(p => p.Id).FirstAsync());

    // a document uploaded for a registration (the tests store it in FakeDocumentStorage)
    public async Task<Guid> Document(string type = "License")
    {
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent("%PDF-1.4 test"u8.ToArray()), "file", "license.pdf");
        content.Add(new StringContent(type), "type");
        var response = await Client().PostAsync("AgencyDocument", content);
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        return (await Value(response)).GetProperty("id").GetGuid();
    }

    // a user of the agency with the role (EmployeeAgency or ManagerAgency), logged in
    public async Task<Session> AgencyUser(Session admin, string role)
    {
        var email = $"{Unique("user")}@tests.com";
        var register = await Client(admin).PostAsJsonAsync("UserAgency", new RegisterUserAgencyRequest
        {
            Email = email, Password = "password", Name = "User", Role = role
        });
        register.EnsureSuccessStatusCode();

        return await Login(email, "password");
    }

    public async Task<Session> Login(string email, string password)
    {
        var response = await Client().PostAsJsonAsync("auth/login", new LoginRequest
        {
            Email = email, Password = password
        });
        response.EnsureSuccessStatusCode();
        var value = await Value(response);

        return new Session(value.GetProperty("id").GetGuid(), value.GetProperty("token").GetString()!);
    }

    // the admin of the app (of the configuration)
    public Task<Session> AppAdmin() => Login(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

    // an employee of the app, registered by its admin, logged in
    public async Task<Session> AppEmployee()
    {
        var email = $"{Unique("employee")}@tests.com";
        var register = await Client(await AppAdmin()).PostAsJsonAsync("UserApp", new RegisterUserAppRequest
        {
            Email = email, Password = "password", Name = "Employee"
        });
        register.EnsureSuccessStatusCode();

        return await Login(email, "password");
    }

    // PATCH {resource}/{id}/activation
    public Task<HttpResponseMessage> SetActive(Session? session, string resource, Guid id, bool isActive)
    {
        return Client(session).PatchAsJsonAsync($"{resource}/{id}/activation", new ActivationRequest { IsActive = isActive });
    }

    public async Task<Guid> Hotel()
    {
        return await _factory.WithContext(async context =>
        {
            var image = new Image(Unique("image"), $"https://images.tests.com/{Guid.NewGuid():N}");
            context.Add(image);
            var city = new City(Unique("city"), "CU", image.Id);
            context.Add(city);
            await context.SaveChangesAsync();

            var place = new TouristPlace(Unique("place"), "Description", "Address", city.Id, image.Id);
            context.Add(place);
            await context.SaveChangesAsync();

            var hotel = new Hotel(Unique("hotel"), HotelCategory.FiveStars, place.Id, image.Id);
            context.Add(hotel);
            await context.SaveChangesAsync();

            return hotel.Id;
        });
    }

    public async Task<Guid> Image()
    {
        return await _factory.WithContext(async context =>
        {
            var image = new Image(Unique("image"), $"https://images.tests.com/{Guid.NewGuid():N}");
            context.Add(image);
            await context.SaveChangesAsync();
            return image.Id;
        });
    }

    // a hotel offer of the agency, which also creates its single offer package
    public async Task<Guid> HotelOffer(Session agency, int availability = 10, decimal price = 100,
        double startsInDays = 10)
    {
        var response = await Client(agency).PostAsJsonAsync("HotelOffer", new HotelOfferRequest
        {
            Name = Unique("offer"), Availability = availability, Description = "Description", Price = price,
            StartDate = DateTimeOffset.UtcNow.AddDays(startsInDays), EndDate = DateTimeOffset.UtcNow.AddDays(startsInDays + 5),
            ImageId = await Image(), Facilities = [], HotelId = await Hotel()
        });
        response.EnsureSuccessStatusCode();

        return (await Value(response)).GetProperty("id").GetGuid();
    }

    // a hotel offer without dates, sold until saleUntil (always without it)
    public async Task<Guid> OpenHotelOffer(Session agency, DateTimeOffset? saleUntil = null)
    {
        var response = await Client(agency).PostAsJsonAsync("HotelOffer", new HotelOfferRequest
        {
            Name = Unique("offer"), Availability = 10, Description = "Description", Price = 100,
            SaleUntil = saleUntil, ImageId = await Image(), Facilities = [], HotelId = await Hotel()
        });
        response.EnsureSuccessStatusCode();

        return (await Value(response)).GetProperty("id").GetGuid();
    }

    // a package of hotel offers of the agency
    public async Task<Guid> Package(Session agency, decimal discount, params Guid[] hotelOffers)
    {
        var response = await Client(agency).PostAsJsonAsync("Package", new PackageRequest
        {
            Name = Unique("package"), Description = "Description", Discount = discount,
            HotelOffers = hotelOffers, ExcursionOffers = [], FlightOffers = []
        });
        response.EnsureSuccessStatusCode();

        return (await Value(response)).GetProperty("id").GetGuid();
    }

    public Task<HttpResponseMessage> ReservePackage(Session tourist, Guid packageId, int people = 1,
        DateTimeOffset? travelDate = null)
    {
        return Client(tourist).PostAsJsonAsync("ReserveTourist", new ReserveTouristRequest
        {
            Id = packageId, IsSingleOffer = false, TravelDate = travelDate, UserIdentity = Identity(),
            UserIdentities = Enumerable.Range(0, people).Select(_ => Identity()).ToList()
        });
    }

    public Task<HttpResponseMessage> ReserveOffer(Session tourist, Guid offerId, int people = 1,
        DateTimeOffset? travelDate = null)
    {
        return Client(tourist).PostAsJsonAsync("ReserveTourist", new ReserveTouristRequest
        {
            Id = offerId, IsSingleOffer = true, TravelDate = travelDate, UserIdentity = Identity(),
            UserIdentities = Enumerable.Range(0, people).Select(_ => Identity()).ToList()
        });
    }
}
