using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using WebApplication1.Models;

namespace WebApplication1.Services;

public class ReceiptService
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
                page.Size(PageSizes.A5);
                page.Margin(30);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontFamily("Lato").FontSize(11).FontColor(Navy));

                page.Header().BorderTop(3).BorderColor(Navy).PaddingTop(14).Column(header =>
                {
                    header.Item().Row(row =>
                    {
                        row.RelativeItem().AlignMiddle().Text("FATURA ÖDEME SİSTEMİ")
                            .FontSize(10).Bold().FontColor(Muted);
                        row.AutoItem().Background(Green).PaddingHorizontal(10).PaddingVertical(5)
                            .Text("ÖDEME BAŞARILI").FontColor(Colors.White).FontSize(9).Bold();
                    });
                    header.Item().PaddingTop(6).Text("ÖDEME MAKBUZU").FontSize(24).Bold();
                });

                page.Content().PaddingTop(20).Column(col =>
                {
                    col.Spacing(16);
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

                    col.Item().Background(Navy).Padding(15).Row(row =>
                    {
                        row.RelativeItem().AlignMiddle().Text("TOPLAM ÖDENEN")
                            .FontColor(Colors.White).FontSize(10).Bold();
                        row.AutoItem().Text(p.Amount.ToString("N2", Turkish) + " TL")
                            .FontColor(Colors.White).FontSize(22).Bold();
                    });
                });

                page.Footer().BorderTop(1).BorderColor(Divider).PaddingTop(10).Column(footer =>
                {
                    footer.Spacing(3);
                    footer.Item().AlignCenter().Text("Bu belge elektronik ortamda oluşturulmuştur.")
                        .FontSize(9).FontColor(Muted);
                    footer.Item().AlignCenter().Text("Bu makbuz bir simülasyon ortamında oluşturulmuştur.")
                        .FontSize(9).FontColor(Muted);
                });
            });
        });

        return doc.GeneratePdf();
    }

    private static void Section(IContainer container, string title, params (string Label, string Value)[] fields)
    {
        container.Column(section =>
        {
            section.Item().PaddingBottom(6).Text(title).FontSize(10).Bold();
            section.Item().Background(Panel).PaddingHorizontal(12).Column(rows =>
            {
                foreach (var (label, value) in fields)
                {
                    rows.Item().PaddingVertical(7).Row(row =>
                    {
                        row.RelativeItem(2).Text(label).FontColor(Muted);
                        row.RelativeItem(3).AlignRight().Text(value).SemiBold();
                    });
                }
            });
        });
    }
}
