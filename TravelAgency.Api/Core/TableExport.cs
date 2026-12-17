using System.Collections;
using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Xml;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using TravelAgency.Core;
using TravelAgency.Logic.Request;

namespace TravelAgency.Api.Core;

// Writes the rows of a list as CSV or Excel (#35), streamed: each row is serialized as the list would
// answer it (the JSON of $select/$expand) and flattened into columns: package.name, and the values of a
// collection joined with " | ". The columns are the ones of the first rows; the headers are the names of
// the fields in the language of the request.
public class ExportResult : IActionResult
{
    // the rows read to find the columns before writing
    private const int Sample = 100;

    private readonly IAsyncEnumerable<object> _rows;
    private readonly Type _type;
    private readonly ExportRequest _export;
    private readonly string _name;
    private readonly IReadOnlyList<string> _emptyColumns;

    // emptyColumns: the columns of an export without rows (the ones of $select, or the fields of the type)
    public ExportResult(IAsyncEnumerable<object> rows, Type type, ExportRequest export, string name,
        IReadOnlyList<string>? emptyColumns = null)
    {
        _rows = rows;
        _type = type;
        _export = export;
        _name = name;
        _emptyColumns = emptyColumns ?? ScalarColumns(type);
    }

    // the fields of a type that are not objects or collections, camelCase, without the ones never serialized
    public static List<string> ScalarColumns(Type type) => type
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(p => p.GetCustomAttribute<System.Text.Json.Serialization.JsonIgnoreAttribute>() is null)
        .Where(p =>
        {
            var t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
            return t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) || t == typeof(Guid) ||
                   t == typeof(DateTime) || t == typeof(DateTimeOffset);
        })
        .Select(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name)).ToList();

    public static string FileName(string name, string format, DateTimeOffset now) =>
        $"{name}-{now:yyyy-MM-dd}.{format}";

    public async Task ExecuteResultAsync(ActionContext context)
    {
        var http = context.HttpContext;
        var cancellation = http.RequestAborted;
        var json = http.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;
        var now = http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();

        var columns = new List<string>();
        var sample = new List<Dictionary<string, object?>>();
        await using var enumerator = _rows.GetAsyncEnumerator(cancellation);
        var more = await enumerator.MoveNextAsync();
        while (more && sample.Count < Sample)
        {
            var row = Flatten(enumerator.Current, json);
            foreach (var key in row.Keys.Where(k => !columns.Contains(k)).ToList()) columns.Add(key);
            sample.Add(row);
            more = await enumerator.MoveNextAsync();
        }

        async IAsyncEnumerable<Dictionary<string, object?>> Rows()
        {
            foreach (var row in sample) yield return row;
            while (more)
            {
                yield return Flatten(enumerator.Current, json);
                more = await enumerator.MoveNextAsync();
            }
        }

        if (columns.Count == 0) columns.AddRange(_emptyColumns);

        var decimals = columns.Select(c => IsDecimal(_type, c)).ToArray();
        var headers = columns.Select(Header).ToArray();

        var response = http.Response;
        response.Headers.ContentDisposition = new System.Net.Http.Headers.ContentDispositionHeaderValue("attachment")
        {
            FileName = FileName(_name, _export.Format, now)
        }.ToString();

        if (_export.Format == ExportFormats.Xlsx)
        {
            response.ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
            await WriteXlsx(response, columns, headers, decimals, Rows(), cancellation);
        }
        else
        {
            response.ContentType = "text/csv; charset=utf-8";
            await WriteCsv(response.Body, columns, headers, decimals, Rows(), _export.Delimiter, cancellation);
        }
    }

    // ---- the columns

    private static Dictionary<string, object?> Flatten(object row, JsonSerializerOptions json)
    {
        var values = new Dictionary<string, object?>();
        Flatten(JsonSerializer.SerializeToElement(row, row.GetType(), json), "", values);
        return values;
    }

    private static void Flatten(JsonElement element, string path, Dictionary<string, object?> values)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                    Flatten(property.Value, path.Length == 0 ? property.Name : $"{path}.{property.Name}", values);
                break;
            case JsonValueKind.Array:
                var items = new Dictionary<string, List<string>>();
                foreach (var item in element.EnumerateArray())
                {
                    var inner = new Dictionary<string, object?>();
                    Flatten(item, path, inner);
                    foreach (var (key, value) in inner)
                    {
                        if (!items.TryGetValue(key, out var list)) items[key] = list = [];
                        if (value is not null) list.Add(Convert.ToString(value, CultureInfo.InvariantCulture) ?? "");
                    }
                }
                if (items.Count == 0) values.TryAdd(path, null);
                foreach (var (key, list) in items) values[key] = string.Join(" | ", list);
                break;
            case JsonValueKind.Number:
                values[path] = element.GetDecimal();
                break;
            case JsonValueKind.True:
            case JsonValueKind.False:
                values[path] = element.GetBoolean();
                break;
            case JsonValueKind.String:
                values[path] = element.GetString();
                break;
            default:
                values[path] = null;
                break;
        }
    }

    // a money amount (decimal), written with 2 decimals
    private static bool IsDecimal(Type type, string path)
    {
        Type? current = type;
        foreach (var segment in path.Split('.'))
        {
            var property = current?.GetProperty(segment,
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (property is null) return false;
            current = Element(property.PropertyType);
        }

        return current == typeof(decimal);
    }

    private static Type Element(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(string) || !typeof(IEnumerable).IsAssignableFrom(type)) return type;
        return type.IsArray
            ? type.GetElementType()!
            : type.GetGenericArguments().FirstOrDefault() ?? type;
    }

    // package.name -> "Package · Name", with the names of the fields of the messages
    private static string Header(string path) => string.Join(" · ", path.Split('.').Select(segment =>
    {
        if (segment.Length == 0) return segment;
        var pascal = char.ToUpperInvariant(segment[0]) + segment[1..];
        return Messages.Field(pascal) ?? Humanize(pascal);
    }));

    private static string Humanize(string pascal)
    {
        var text = new StringBuilder();
        foreach (var c in pascal)
        {
            if (char.IsUpper(c) && text.Length > 0) text.Append(' ').Append(char.ToLowerInvariant(c));
            else text.Append(c);
        }

        return text.ToString();
    }

    private static string? Text(object? value, bool isDecimal) => value switch
    {
        null => null,
        decimal d when isDecimal => d.ToString("0.00", CultureInfo.InvariantCulture),
        decimal d => d.ToString(CultureInfo.InvariantCulture),
        bool b => b ? "true" : "false",
        string s => Safe(s),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)
    };

    // a text that a spreadsheet would run as a formula starts with a quote (CSV injection)
    private static string Safe(string text) =>
        text.Length > 0 && text[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + text : text;

    // ---- CSV (RFC 4180, UTF-8 with BOM so Excel reads the accents)

    private static async Task WriteCsv(Stream body, List<string> columns, string[] headers, bool[] decimals,
        IAsyncEnumerable<Dictionary<string, object?>> rows, string delimiter, CancellationToken cancellation)
    {
        await using var writer = new StreamWriter(body, new UTF8Encoding(true), 16 * 1024);
        await writer.WriteAsync(string.Join(delimiter, headers.Select(h => Quote(h, delimiter))) + "\r\n");
        var count = 0;
        await foreach (var row in rows.WithCancellation(cancellation))
        {
            var line = string.Join(delimiter, columns.Select((c, i) =>
                Quote(Text(row.GetValueOrDefault(c), decimals[i]) ?? "", delimiter)));
            await writer.WriteAsync(line + "\r\n");
            if (++count % 500 == 0) await writer.FlushAsync(cancellation);
        }

        await writer.FlushAsync(cancellation);
    }

    private static string Quote(string value, string delimiter) =>
        value.Contains(delimiter) || value.Contains('"') || value.Contains('\n') || value.Contains('\r')
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;

    // ---- Excel: a minimal workbook (one sheet, inline strings), written to a temporary file because a zip
    // is not written to the response as it goes

    private static async Task WriteXlsx(HttpResponse response, List<string> columns, string[] headers,
        bool[] decimals, IAsyncEnumerable<Dictionary<string, object?>> rows, CancellationToken cancellation)
    {
        var path = Path.GetTempFileName();
        try
        {
            await using (var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 64 * 1024,
                             FileOptions.Asynchronous))
            using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
            {
                Part(zip, "[Content_Types].xml", """
                    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                    <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/></Types>
                    """);
                Part(zip, "_rels/.rels", """
                    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                    <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>
                    """);
                Part(zip, "xl/workbook.xml", """
                    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                    <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="Export" sheetId="1" r:id="rId1"/></sheets></workbook>
                    """);
                Part(zip, "xl/_rels/workbook.xml.rels", """
                    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                    <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>
                    """);
                Part(zip, "xl/styles.xml", """
                    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                    <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><numFmts count="1"><numFmt numFmtId="164" formatCode="0.00"/></numFmts><fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts><fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills><borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs><cellXfs count="3"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/><xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0" applyFont="1"/><xf numFmtId="164" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/></cellXfs></styleSheet>
                    """);

                var entry = zip.CreateEntry("xl/worksheets/sheet1.xml", CompressionLevel.Fastest);
                await using var stream = entry.Open();
                await using var xml = XmlWriter.Create(stream, new XmlWriterSettings { Async = true, Encoding = new UTF8Encoding(false) });
                const string ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                await xml.WriteStartDocumentAsync(true);
                await xml.WriteStartElementAsync(null, "worksheet", ns);
                await xml.WriteStartElementAsync(null, "sheetData", ns);

                await XlsxRow(xml, ns, 1, headers.Select(h => (object?)h).ToArray(), null, header: true);
                var number = 1;
                await foreach (var row in rows.WithCancellation(cancellation))
                    await XlsxRow(xml, ns, ++number, columns.Select(c => row.GetValueOrDefault(c)).ToArray(), decimals,
                        header: false);

                await xml.WriteEndElementAsync();
                await xml.WriteEndElementAsync();
                await xml.WriteEndDocumentAsync();
                await xml.FlushAsync();
            }

            response.ContentLength = new FileInfo(path).Length;
            await using var read = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024,
                FileOptions.Asynchronous);
            await read.CopyToAsync(response.Body, cancellation);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static void Part(ZipArchive zip, string name, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name, CompressionLevel.Fastest).Open(), new UTF8Encoding(false));
        writer.Write(content.Trim());
    }

    private static async Task XlsxRow(XmlWriter xml, string ns, int number, object?[] values, bool[]? decimals,
        bool header)
    {
        await xml.WriteStartElementAsync(null, "row", ns);
        await xml.WriteAttributeStringAsync(null, "r", null, number.ToString(CultureInfo.InvariantCulture));
        for (var i = 0; i < values.Length; i++)
        {
            var value = values[i];
            if (value is null) continue;

            await xml.WriteStartElementAsync(null, "c", ns);
            await xml.WriteAttributeStringAsync(null, "r", null, Column(i) + number.ToString(CultureInfo.InvariantCulture));
            switch (value)
            {
                case decimal d:
                    if (decimals?[i] == true) await xml.WriteAttributeStringAsync(null, "s", null, "2");
                    await xml.WriteElementStringAsync(null, "v", ns, d.ToString(CultureInfo.InvariantCulture));
                    break;
                case bool b:
                    await xml.WriteAttributeStringAsync(null, "t", null, "b");
                    await xml.WriteElementStringAsync(null, "v", ns, b ? "1" : "0");
                    break;
                default:
                    if (header) await xml.WriteAttributeStringAsync(null, "s", null, "1");
                    await xml.WriteAttributeStringAsync(null, "t", null, "inlineStr");
                    await xml.WriteStartElementAsync(null, "is", ns);
                    await xml.WriteStartElementAsync(null, "t", ns);
                    await xml.WriteAttributeStringAsync("xml", "space", null, "preserve");
                    await xml.WriteStringAsync(XmlSafe(Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""));
                    await xml.WriteEndElementAsync();
                    await xml.WriteEndElementAsync();
                    break;
            }

            await xml.WriteEndElementAsync();
        }

        await xml.WriteEndElementAsync();
    }

    // A, B... Z, AA...
    private static string Column(int index)
    {
        var name = "";
        for (index++; index > 0; index = (index - 1) / 26) name = (char)('A' + (index - 1) % 26) + name;
        return name;
    }

    private static string XmlSafe(string text) => new(text.Where(XmlConvert.IsXmlChar).ToArray());
}
