using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using WebApplication1.Models;

namespace WebApplication1.Services;

public class ReceiptService : IReceiptService
{
    private const string Navy = "#16324F";
    private const string Green = "#15803D";
    private const string Muted = "#4C6276";
    private const string Panel = "#F3F5F7";
    private const string Divider = "#DAE1E7";
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public byte[] Create(Payment p)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var lastFour = p.CardLast4 is { Length: 4 } && p.CardLast4.All(char.IsAsciiDigit)
            ? p.CardLast4 : "****";

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(42);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontFamily("Lato").FontSize(15).FontColor(Navy));

                page.Header().BorderTop(4).BorderColor(Navy).PaddingTop(20).Column(header =>
                {
                    header.Item().Row(row =>
                    {
                        row.RelativeItem().AlignMiddle().Text("FATURA ÖDEME SİSTEMİ")
                            .FontSize(14).Bold().FontColor(Muted);
                        row.AutoItem().Background(Green).PaddingHorizontal(14).PaddingVertical(7)
                            .Text("ÖDEME BAŞARILI").FontColor(Colors.White).FontSize(12).Bold();
                    });
                    header.Item().PaddingTop(9).Text("ÖDEME MAKBUZU").FontSize(34).Bold();
                });

                page.Content().PaddingTop(28).Column(col =>
                {
                    col.Spacing(23);
                    Section(col.Item(), "MAKBUZ BİLGİLERİ",
                        ("Makbuz Numarası", p.ReceiptNo),
                        ("Ödeme Tarihi", p.PaidAt.ToString("dd.MM.yyyy", Turkish)),
                        ("Ödeme Saati", p.PaidAt.ToString("HH:mm:ss", Turkish)));
                    Section(col.Item(), "FATURA BİLGİLERİ",
                        ("Abone Numarası", p.SubscriberNo),
                        ("Fatura Türü", p.BillType));
                    Section(col.Item(), "ÖDEME BİLGİLERİ",
                        ("Ödeme Yöntemi", "Kart ile Ödeme"),
                        ("Kart Numarası", $"**** **** **** {lastFour}"));

                    col.Item().Background(Navy).Padding(21).Row(row =>
                    {
                        row.RelativeItem().AlignMiddle().Text("TOPLAM ÖDENEN")
                            .FontColor(Colors.White).FontSize(14).Bold();
                        row.AutoItem().Text(p.Amount.ToString("N2", Turkish) + " TL")
                            .FontColor(Colors.White).FontSize(31).Bold();
                    });
                });

                page.Footer().BorderTop(1).BorderColor(Divider).PaddingTop(14).Column(footer =>
                {
                    footer.Spacing(4);
                    footer.Item().AlignCenter().Text("Bu belge elektronik ortamda oluşturulmuştur.")
                        .FontSize(12).FontColor(Muted);
                    footer.Item().AlignCenter().Text("Bu makbuz bir simülasyon ortamında oluşturulmuştur.")
                        .FontSize(12).FontColor(Muted);
                });
            });
        });

        return doc.GeneratePdf();
    }

    private static void Section(IContainer container, string title, params (string Label, string Value)[] fields)
    {
        container.Column(section =>
        {
            section.Item().PaddingBottom(9).Text(title).FontSize(14).Bold();
            section.Item().Background(Panel).PaddingHorizontal(17).Column(rows =>
            {
                foreach (var (label, value) in fields)
                {
                    rows.Item().PaddingVertical(11).Row(row =>
                    {
                        row.RelativeItem(2).Text(label).FontColor(Muted);
                        row.RelativeItem(3).AlignRight().Text(value).SemiBold();
                    });
                }
            });
        });
    }
}
