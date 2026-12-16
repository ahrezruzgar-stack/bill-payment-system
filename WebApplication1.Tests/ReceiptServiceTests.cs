using UglyToad.PdfPig;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Tests;

public class ReceiptServiceTests(LocalizedServices services) : IClassFixture<LocalizedServices>
{
    private readonly ReceiptService service = services.Turkish<ReceiptService>();

    private static Payment SamplePayment() => new()
    {
        Id = 7,
        ReceiptNo = "RCP-1234abcd",
        SubscriberNo = "003216",
        BillType = "Doğalgaz",
        Amount = 1580m,
        CardLast4 = "0042",
        PaidAt = new DateTime(2026, 12, 15, 14, 38, 26)
    };

    [Fact]
    public void GeneratedBytesStartWithPdfSignature()
    {
        var bytes = service.Create(SamplePayment());

        Assert.NotEmpty(bytes);
        Assert.True(bytes.AsSpan().StartsWith("%PDF-"u8));
    }

    [Fact]
    public void StandardReceiptFitsOnePortraitA4Page()
    {
        var bytes = service.Create(SamplePayment());

        using var pdf = PdfDocument.Open(bytes);
        Assert.Equal(1, pdf.NumberOfPages);
        var page = pdf.GetPage(1);
        // A4 dimensions in PDF points, allowing for rounding.
        Assert.InRange((double)page.Width, 594, 596);
        Assert.InRange((double)page.Height, 841, 843);
    }

    [Fact]
    public void ReceiptContainsTurkishTextFormattedAmountDateAndMaskedCard()
    {
        var payment = SamplePayment();

        var text = ReadText(service.Create(payment));

        Assert.Contains("ÖDEME MAKBUZU", text);
        Assert.Contains("ÖDEME BAŞARILI", text);
        Assert.Contains("Doğalgaz", text);
        Assert.Contains("1.580,00 TL", text);
        Assert.Contains("**** **** **** 0042", text);
        Assert.Contains("15.12.2026", text);
        Assert.Contains("14:38:26", text);
        Assert.Contains(payment.SubscriberNo, text);
        Assert.Contains(payment.ReceiptNo, text);
    }

    [Fact]
    public void UnexpectedFullNumberIsCompletelyMasked()
    {
        var payment = SamplePayment();
        payment.CardLast4 = "4111111111111111";

        var text = ReadText(service.Create(payment));

        Assert.DoesNotContain(payment.CardLast4, text);
        Assert.Contains("**** **** **** ****", text);
    }

    [Fact]
    public void EachReceiptContainsOnlyItsOwnPaymentDetails()
    {
        var first = SamplePayment();
        var second = SamplePayment();
        second.ReceiptNo = "RCP-8765dcba";
        second.SubscriberNo = "987123";
        second.Amount = 350.75m;
        second.BillType = "Elektrik";

        var firstText = ReadText(service.Create(first));
        var secondText = ReadText(service.Create(second));

        Assert.Contains(first.ReceiptNo, firstText);
        Assert.DoesNotContain(second.ReceiptNo, firstText);
        Assert.Contains(second.ReceiptNo, secondText);
        Assert.Contains(second.SubscriberNo, secondText);
        Assert.Contains("350,75 TL", secondText);
        Assert.DoesNotContain(first.ReceiptNo, secondText);
        Assert.DoesNotContain(first.SubscriberNo, secondText);
    }

    [Fact]
    public void GeneratingReceiptDoesNotModifyPayment()
    {
        var payment = SamplePayment();

        service.Create(payment);

        Assert.Equivalent(SamplePayment(), payment, strict: true);
    }

    private static string ReadText(byte[] bytes)
    {
        using var pdf = PdfDocument.Open(bytes);
        return pdf.GetPage(1).Text;
    }
}
