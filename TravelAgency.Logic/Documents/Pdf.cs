using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace TravelAgency.Logic.Documents;

// The PDFs of the API (QuestPDF, community license): a title, rows of label and value, sections and an
// optional QR code
public static class Pdf
{
    static Pdf()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public record Section(string Title, IReadOnlyList<(string Label, string Value)> Rows);

    public static byte[] Document(string title, string subtitle, IEnumerable<Section> sections, string? qr = null,
        string? footer = null) =>
        QuestPDF.Fluent.Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(40);
            page.DefaultTextStyle(t => t.FontSize(11));

            page.Header().Column(column =>
            {
                column.Item().Text(title).FontSize(20).Bold();
                column.Item().Text(subtitle).FontColor(Colors.Grey.Darken1);
            });

            page.Content().PaddingVertical(16).Column(column =>
            {
                column.Spacing(14);
                if (qr is not null)
                    column.Item().AlignCenter().Width(180).Height(180).Image(Qr(qr));

                foreach (var section in sections)
                {
                    column.Item().Column(block =>
                    {
                        block.Item().PaddingBottom(4).Text(section.Title).FontSize(13).SemiBold();
                        foreach (var (label, value) in section.Rows)
                            block.Item().Row(row =>
                            {
                                row.ConstantItem(150).Text(label).FontColor(Colors.Grey.Darken2);
                                row.RelativeItem().Text(value);
                            });
                    });
                }
            });

            page.Footer().AlignCenter().Text(footer ?? "").FontSize(9).FontColor(Colors.Grey.Darken1);
        })).GeneratePdf();

    // a PNG of a QR code
    public static byte[] Qr(string content)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(10);
    }
}
