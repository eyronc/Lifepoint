using Lifepoint.Application.Abstractions;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Lifepoint.Infrastructure.Documents;

/// <summary>
/// The official prescription, rendered with QuestPDF (Community license: free for individuals and organisations
/// under USD 1M annual revenue; see README). A4, clinic colours, one table of medicines.
/// </summary>
internal sealed class PrescriptionDocument : IPrescriptionDocument
{
    private const string Forest = "#065F46";
    private const string Mint = "#D1FAE5";
    private const string Teal = "#1CA4AC";
    private const string Muted = "#5D6B72";

    private static readonly string Mark = LoadMark();

    static PrescriptionDocument() => QuestPDF.Settings.License = LicenseType.Community;

    public byte[] Render(PrescriptionDocumentData data) =>
        Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(40);
            page.DefaultTextStyle(t => t.FontSize(10.5f).FontColor(Colors.Black));

            page.Header().Element(header => Header(header, data));
            page.Content().PaddingVertical(18).Element(content => Content(content, data));
            page.Footer().Element(footer => Footer(footer, data));
        }))
        .WithMetadata(new DocumentMetadata
        {
            Title = $"Prescription {data.PrescriptionNumber}",
            Author = "Lifepoint Medical Center",
            Subject = $"Prescription for {data.PatientName}",
        })
        .GeneratePdf();

    private static void Header(IContainer container, PrescriptionDocumentData data) =>
        container.BorderBottom(2).BorderColor(Forest).PaddingBottom(10).Row(row =>
        {
            row.ConstantItem(46).Height(46).Svg(Mark);
            row.ConstantItem(12);
            row.RelativeItem().Column(col =>
            {
                col.Item().Text("Lifepoint Medical Center").FontSize(18).Bold().FontColor(Forest);
                col.Item().Text("Official prescription").FontSize(10).FontColor(Teal);
            });
            row.ConstantItem(170).AlignRight().Column(col =>
            {
                col.Item().AlignRight().Text(data.PrescriptionNumber).Bold().FontColor(Forest);
                col.Item().AlignRight().Text($"Issued {data.IssuedOn}").FontSize(9).FontColor(Muted);
            });
        });

    private static void Content(IContainer container, PrescriptionDocumentData data) =>
        container.Column(col =>
        {
            col.Spacing(14);

            col.Item().Row(row =>
            {
                row.RelativeItem().Element(Box).Column(c =>
                {
                    Label(c, "Patient");
                    c.Item().Text(data.PatientName).Bold().FontSize(12);
                    c.Item().Text($"Born {data.PatientDateOfBirth}").FontColor(Muted);
                });
                row.ConstantItem(12);
                row.RelativeItem().Element(Box).Column(c =>
                {
                    Label(c, "Prescriber");
                    c.Item().Text(data.DoctorName).Bold().FontSize(12);
                    c.Item().Text($"{data.DoctorSpecialty} · License {data.DoctorLicense}").FontColor(Muted);
                });
            });

            col.Item().Text($"{data.VisitType} on {data.VisitOn}").FontColor(Muted);

            // Plain "Rx": the bundled font has no U+211E glyph, and server images may not either.
            col.Item().Text("Rx").FontSize(22).Bold().FontColor(Forest);

            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.ConstantColumn(22);
                    c.RelativeColumn(3);
                    c.RelativeColumn(2);
                    c.RelativeColumn(2);
                    c.RelativeColumn(2);
                });

                table.Header(h =>
                {
                    foreach (var title in new[] { "#", "Medicine", "Dosage", "How often", "How long" })
                        h.Cell().Background(Mint).Padding(6).Text(title).Bold().FontColor(Forest).FontSize(9.5f);
                });

                var n = 0;
                foreach (var item in data.Items)
                {
                    n++;
                    table.Cell().Element(Cell).Text(n.ToString());
                    table.Cell().Element(Cell).Column(c =>
                    {
                        c.Item().Text(item.Drug).Bold();
                        if (!string.IsNullOrWhiteSpace(item.Instructions))
                            c.Item().Text(item.Instructions).FontSize(9).Italic().FontColor(Muted);
                    });
                    table.Cell().Element(Cell).Text(item.Dosage);
                    table.Cell().Element(Cell).Text(item.Frequency);
                    table.Cell().Element(Cell).Text(item.Duration);
                }
            });

            col.Item().PaddingTop(30).AlignRight().Width(220).Column(c =>
            {
                c.Item().BorderBottom(1).BorderColor(Muted).PaddingBottom(4).AlignCenter()
                    .Text($"Electronically signed by {data.DoctorName}").FontSize(9.5f);
                c.Item().AlignCenter().Text($"License {data.DoctorLicense}").FontSize(9).FontColor(Muted);
            });
        });

    private static void Footer(IContainer container, PrescriptionDocumentData data) =>
        container.BorderTop(1).BorderColor(Mint).PaddingTop(6).Row(row =>
        {
            row.RelativeItem().Text($"Verify with Lifepoint Medical Center, quoting {data.PrescriptionNumber}.")
                .FontSize(8.5f).FontColor(Muted);
            row.AutoItem().Text(t =>
            {
                t.DefaultTextStyle(s => s.FontSize(8.5f).FontColor(Muted));
                t.Span("Page ");
                t.CurrentPageNumber();
                t.Span(" of ");
                t.TotalPages();
            });
        });

    private static IContainer Box(IContainer c) => c.Border(1).BorderColor(Mint).Background("#F7FDFA").Padding(10);

    private static IContainer Cell(IContainer c) => c.BorderBottom(1).BorderColor("#E6EEF0").PaddingVertical(6).PaddingHorizontal(6);

    private static void Label(ColumnDescriptor c, string text) =>
        c.Item().Text(text.ToUpperInvariant()).FontSize(8).Bold().FontColor(Teal).LetterSpacing(0.05f);

    private static string LoadMark()
    {
        using var stream = typeof(PrescriptionDocument).Assembly.GetManifestResourceStream("Lifepoint.Infrastructure.Documents.lifepoint-mark.svg")
            ?? throw new InvalidOperationException("The embedded logo mark is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
