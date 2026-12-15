using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Xml.Linq;
using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// The API answers in English (by default) or Spanish: the messages of the services in detail, the
// validation messages with the names of the fields, and the titles of the errors.
[Collection(nameof(ApiCollection))]
public class LocalizationTests
{
    private readonly Scenario _scenario;

    public LocalizationTests(ApiFactory factory)
    {
        _scenario = new Scenario(factory);
    }

    private static string Resources(string file)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName, "TravelAgency.sln"))) dir = dir.Parent!;
        return Path.Combine(dir.FullName, "TravelAgency.Core", "Resources", file);
    }

    private static string[] Keys(string file) => XDocument.Load(Resources(file)).Root!.Elements("data")
        .Select(d => d.Attribute("name")!.Value).Order().ToArray();

    [Fact]
    public void Both_languages_have_the_same_keys()
    {
        Assert.Equal(Keys("Messages.resx"), Keys("Messages.es.resx"));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("es")]
    public void Every_message_has_a_translation(string culture)
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo(culture);
        try
        {
            var messages = typeof(Messages).GetProperties(BindingFlags.Public | BindingFlags.Static)
                .Where(p => p.PropertyType == typeof(string));
            foreach (var message in messages)
                Assert.NotEqual(message.Name, (string)message.GetValue(null)!);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    private HttpClient Client(string? language, Session? session = null)
    {
        var client = _scenario.Client(session);
        if (language is not null) client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
        return client;
    }

    [Theory]
    [InlineData(null, "Incorrect email or password", "Bad Request")]
    [InlineData("en", "Incorrect email or password", "Bad Request")]
    [InlineData("es", "Correo o contraseña incorrectos", "Solicitud incorrecta")]
    [InlineData("es-ES,es;q=0.9", "Correo o contraseña incorrectos", "Solicitud incorrecta")]
    [InlineData("fr", "Incorrect email or password", "Bad Request")]
    public async Task The_errors_of_the_services_are_in_the_language_of_the_request(string? language,
        string detail, string title)
    {
        var response = await Client(language).PostAsJsonAsync("auth/login",
            new LoginRequest { Email = $"{Scenario.Unique("nobody")}@tests.com", Password = "password" });

        var problem = await Scenario.Value(response);
        Assert.Equal(detail, problem.GetProperty("detail").GetString());
        Assert.Equal(title, problem.GetProperty("title").GetString());
    }

    [Fact]
    public async Task The_language_can_be_chosen_in_the_query()
    {
        var response = await Client(null).PostAsJsonAsync("auth/login?culture=es",
            new LoginRequest { Email = $"{Scenario.Unique("nobody")}@tests.com", Password = "password" });

        Assert.Equal("Correo o contraseña incorrectos",
            (await Scenario.Value(response)).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task The_validation_messages_and_the_names_of_the_fields_are_translated()
    {
        var response = await Client("es").PostAsJsonAsync("auth/register/tourist", new RegisterTouristRequest
        {
            Email = "not-an-email", Password = "password", Name = "Tourist", UserIdentity = Scenario.Identity()
        });

        var problem = await Scenario.Value(response);
        Assert.Equal("Se produjeron uno o más errores de validación.", problem.GetProperty("title").GetString());
        // the keys stay the names of the fields
        var email = problem.GetProperty("errors").GetProperty("email")[0].GetString()!;
        Assert.Contains("'Correo'", email);
        Assert.Contains("no es una dirección de correo electrónico válida", email);
    }

    [Fact]
    public async Task The_custom_validation_messages_are_translated()
    {
        var agency = await _scenario.Agency();

        var response = await Client("es", agency).PostAsJsonAsync("HotelOffer", new HotelOfferRequest
        {
            Name = Scenario.Unique("offer"), Availability = 1, Description = "Description", Price = 10,
            StartDate = Scenario.InDays(10), EndDate = Scenario.InDays(5), ImageId = await _scenario.Image(),
            Facilities = [], HotelId = await _scenario.Hotel()
        });

        var endDate = (await Scenario.Value(response)).GetProperty("errors").GetProperty("endDate")[0].GetString();
        Assert.Equal("'Fecha de fin' no puede ser anterior a 'Fecha de inicio'.", endDate);
    }

    [Fact]
    public async Task The_errors_of_the_authentication_are_translated()
    {
        var response = await Client("es").PostAsJsonAsync("Package", new PackageRequest());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("No autorizado", (await Scenario.Value(response)).GetProperty("title").GetString());
    }

    [Fact]
    public async Task A_name_that_already_exists_is_a_conflict()
    {
        var agency = await _scenario.Agency();
        var offer = await _scenario.HotelOffer(agency);
        var name = (await Scenario.Value(await _scenario.Client().GetAsync($"HotelOffer/{offer}?$select=name")))
            .GetProperty("name").GetString();

        var response = await Client("es", agency).PostAsJsonAsync("HotelOffer", new HotelOfferRequest
        {
            Name = name!, Availability = 1, Description = "Description", Price = 10,
            StartDate = Scenario.InDays(10), EndDate = Scenario.InDays(15), ImageId = await _scenario.Image(),
            Facilities = [], HotelId = await _scenario.Hotel()
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await Scenario.Value(response);
        Assert.Equal("Ya existe una oferta con este nombre", problem.GetProperty("detail").GetString());
        Assert.Equal("Conflicto", problem.GetProperty("title").GetString());
    }
}
