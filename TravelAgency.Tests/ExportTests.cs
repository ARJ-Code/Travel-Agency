using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using TravelAgency.Core;
using TravelAgency.Logic.Request;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// The exports of the lists (#35): every row of the filter, in its order, with the columns of $select, as
// CSV (RFC 4180, UTF-8 with BOM) or Excel; the same permissions and privacy as the lists
[Collection(nameof(ApiCollection))]
public class ExportTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public ExportTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    private async Task<Guid> CounterSale(Session agency, decimal price, string? person = null)
    {
        var offer = await _scenario.HotelOffer(agency, price: price);
        var identity = Scenario.Identity();
        if (person is not null) identity.Name = person;
        var response = await _scenario.Client(agency).PostAsJsonAsync("ReserveTicket", new ReserveTicketRequest
        {
            Id = offer, IsSingleOffer = true, UserIdentity = Scenario.Identity(), UserIdentities = [identity]
        });
        response.EnsureSuccessStatusCode();
        return (await Scenario.Value(response)).GetProperty("id").GetGuid();
    }

    private static async Task<string[]> Lines(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
    }

    [Fact]
    public async Task An_export_has_every_row_in_order_with_the_selected_columns()
    {
        var agency = await _scenario.Agency();
        await CounterSale(agency, 30);
        await CounterSale(agency, 10);
        await CounterSale(agency, 20.5m);

        // without $top, every row of the filter
        var response = await _scenario.Client(agency).GetAsync("ReserveTicket/export?$select=price,quantity&$orderby=price desc");

        var lines = await Lines(response);
        Assert.Equal(["Price,Quantity", "30.00,1", "20.50,1", "10.00,1"], lines);
        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal($"counter-reserves-{DateTimeOffset.UtcNow:yyyy-MM-dd}.csv",
            response.Content.Headers.ContentDisposition!.FileName!.Trim('"'));
    }

    [Fact]
    public async Task With_top_and_skip_an_export_has_only_the_page_of_the_table()
    {
        var agency = await _scenario.Agency();
        await CounterSale(agency, 30);
        await CounterSale(agency, 10);
        await CounterSale(agency, 20);

        var lines = await Lines(await _scenario.Client(agency)
            .GetAsync("ReserveTicket/export?$select=price&$orderby=price desc&$top=1&$skip=1&$count=true"));

        Assert.Equal(["Price", "20.00"], lines);
    }

    [Fact]
    public async Task The_catalog_and_the_travelers_export_their_tables()
    {
        var hotel = await _scenario.Hotel();
        var lines = await Lines(await _scenario.Client().GetAsync($"Hotel/export?$filter=id eq {hotel}&$select=id"));
        Assert.Equal(["Id", hotel.ToString()], lines);

        var tourist = await _scenario.Tourist();
        var name = Scenario.Unique("traveler");
        (await _scenario.Client(tourist).PostAsJsonAsync("Traveler", new { name, identityDocument = Scenario.Unique("doc"),
            nationalityCode = "CU" })).EnsureSuccessStatusCode();
        Assert.Contains(name, string.Join("\n", await Lines(await _scenario.Client(tourist).GetAsync("Traveler/export"))));
    }

    [Fact]
    public async Task The_people_of_a_reserve_export_one_row_each_for_its_agency_only()
    {
        var agency = await _scenario.Agency();
        var person = Scenario.Unique("person");
        var reserve = await CounterSale(agency, 25, person);

        var lines = await Lines(await _scenario.Client(agency).GetAsync($"ReserveTicket/{reserve}/people/export"));

        Assert.Equal("Name,Identity Document,Nationality Code".Split(',').Length, lines[0].Split(',').Length);
        Assert.Contains(lines, l => l.StartsWith(person + ","));
        Assert.Equal(HttpStatusCode.NotFound,
            (await _scenario.Client(await _scenario.Agency()).GetAsync($"ReserveTicket/{reserve}/people/export")).StatusCode);
    }

    [Fact]
    public async Task The_headers_follow_the_language_and_the_delimiter_can_be_a_semicolon()
    {
        var agency = await _scenario.Agency();
        await CounterSale(agency, 15);
        var client = _scenario.Client(agency);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("es");

        var lines = await Lines(await client.GetAsync("ReserveTicket/export?$select=price,createdAt&delimiter=;"));

        Assert.Equal("Precio;Creado", lines[0]);
        Assert.StartsWith("15.00;", lines[1]);
    }

    [Fact]
    public async Task Commas_quotes_and_line_breaks_are_quoted_and_formulas_are_not_run()
    {
        var agency = await _scenario.Agency();
        var response = await _scenario.Client(agency).PostAsJsonAsync("HotelOffer", new HotelOfferRequest
        {
            Name = "=HYPERLINK(\"x\") " + Scenario.Unique("offer"), Availability = 5, Description = "Sea, \"sun\"\nand sand",
            Price = 10, StartDate = Scenario.InDays(10), EndDate = Scenario.InDays(12), ImageId = await _scenario.Image(),
            Facilities = [], HotelId = await _scenario.Hotel()
        });
        response.EnsureSuccessStatusCode();
        var id = (await Scenario.Value(response)).GetProperty("id").GetGuid();

        var export = await _scenario.Client(agency).GetAsync($"HotelOffer/export?$filter=id eq {id}&$select=name,description");

        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        var text = Encoding.UTF8.GetString((await export.Content.ReadAsByteArrayAsync())[3..]);
        Assert.Contains("\"'=HYPERLINK(\"\"x\"\") ", text);
        Assert.Contains("\"Sea, \"\"sun\"\"\nand sand\"", text);
    }

    [Fact]
    public async Task Expanded_collections_are_joined_in_one_column()
    {
        var agency = await _scenario.Agency();
        var person = Scenario.Unique("person");
        var reserve = await CounterSale(agency, 40, person);

        var lines = await Lines(await _scenario.Client(agency)
            .GetAsync($"ReserveTicket/export?$filter=id eq {reserve}&$select=id&$expand=userIdentities($select=name)"));

        Assert.Equal("People · Name,Id", lines[0]);
        Assert.Contains(person, lines[1]);
    }

    [Fact]
    public async Task An_export_to_excel_is_a_workbook()
    {
        var agency = await _scenario.Agency();
        await CounterSale(agency, 12.5m);

        var response = await _scenario.Client(agency).GetAsync("ReserveTicket/export?format=xlsx&$select=price");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            response.Content.Headers.ContentType!.MediaType);
        using var zip = new ZipArchive(await response.Content.ReadAsStreamAsync());
        using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var sheet = await reader.ReadToEndAsync();
        Assert.Contains("<t xml:space=\"preserve\">Price</t>", sheet);
        Assert.Contains("<v>12.50</v>", sheet);
        Assert.NotNull(zip.GetEntry("xl/workbook.xml"));
    }

    [Fact]
    public async Task Over_the_row_limit_an_export_answers_400()
    {
        var agency = await _scenario.Agency();
        await CounterSale(agency, 10);
        await CounterSale(agency, 20);
        await using var limited = _factory.WithWebHostBuilder(builder => builder.UseSetting("Export:MaxRows", "1"));
        var client = limited.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", agency.Token);

        var response = await client.GetAsync("ReserveTicket/export?$select=price");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(Messages.ExportTooLarge(2, 1), (await Scenario.Value(response)).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task An_agency_exports_only_its_reserves_and_a_tourist_only_theirs()
    {
        var agency = await _scenario.Agency();
        await CounterSale(agency, 10);
        var other = await _scenario.Agency();

        Assert.Equal(["Id"], await Lines(await _scenario.Client(other).GetAsync("ReserveTicket/export?$select=id")));

        var tourist = await _scenario.Tourist();
        var offer = await _scenario.HotelOffer(agency);
        var created = await _scenario.ReserveOffer(tourist, offer);
        var reserve = (await Scenario.Value(created)).GetProperty("id").GetGuid();
        var lines = await Lines(await _scenario.Client(tourist).GetAsync("ReserveTourist/export?$select=id"));
        Assert.Equal(["Id", reserve.ToString()], lines);
    }

    [Fact]
    public async Task Exports_of_personal_data_go_to_the_audit_log()
    {
        var app = await _scenario.AppEmployee();

        (await Lines(await _scenario.Client(app).GetAsync("AdminUser/export?$select=name,email&$filter=role eq 'AdminApp'")))
            .ToList();

        var entries = await Scenario.Value(await _scenario.Client(await _scenario.AppAdmin())
            .GetAsync($"AdminAudit?$filter=userId eq {app.Id} and action eq '{AuditActions.ListExported}'"));
        Assert.Equal(1, entries.GetArrayLength());
        Assert.Equal("users", entries[0].GetProperty("targetType").GetString());
    }

    [Fact]
    public async Task A_dashboard_exports_its_rows()
    {
        var agency = await _scenario.Agency();
        await CounterSale(agency, 70);

        var lines = await Lines(await _scenario.Client(agency).GetAsync("dashboard/agency/employees/export"));

        Assert.EndsWith(",Tickets,People,Revenue", lines[0]);
        Assert.EndsWith(",1,1,70.00", lines[1]);

        var summary = await Lines(await _scenario.Client(agency).GetAsync("dashboard/agency/summary/export"));
        Assert.Contains("Current · Revenue", summary[0]);
        Assert.Equal(2, summary.Length);
    }

    [Theory]
    [InlineData("format=pdf")]
    [InlineData("delimiter=|")]
    [InlineData("$filter=nope eq 1")]
    public async Task Invalid_exports_answer_400(string query)
    {
        var agency = await _scenario.Agency();

        var response = await _scenario.Client(agency).GetAsync($"ReserveTicket/export?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
