using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using WebApplication1.Models;

namespace WebApplication1.Services;

public class ReceiptService
{
    public byte[] Create(Payment p)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A5);
                page.Margin(30);
                page.DefaultTextStyle(x => x.FontSize(12));

                page.Header().Text("ÖDEME MAKBUZU").FontSize(20).Bold();

                page.Content().PaddingVertical(15).Column(col =>
                {
                    col.Spacing(6);
                    col.Item().Text($"Makbuz No: {p.ReceiptNo}");
                    col.Item().Text($"Tarih: {p.PaidAt:dd.MM.yyyy HH:mm}");
                    col.Item().Text($"Abone No: {p.SubscriberNo}");
                    col.Item().Text($"Fatura Türü: {p.BillType}");
                    col.Item().Text($"Tutar: {p.Amount:N2} TL");
                    col.Item().Text($"Kart: **** **** **** {p.CardLast4}");
                });

                page.Footer().AlignCenter().Text("Bu belge elektronik ortamda üretilmiştir.").FontSize(9);
            });
        });

        return doc.GeneratePdf();
    }
}