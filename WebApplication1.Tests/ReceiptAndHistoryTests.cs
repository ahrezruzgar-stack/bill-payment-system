using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using UglyToad.PdfPig;
using WebApplication1.Models;

namespace WebApplication1.Tests;

public class ReceiptAndHistoryTests : PaymentTestApp
{
    private async Task SeedPaymentsAsync(bool duplicate = false)
    {
        await using var db = OpenDatabase();
        db.Payments.AddRange(
            new Payment
            {
                SubscriberNo = "0012", BillType = "Elektrik", Amount = 350.75m,
                CardLast4 = "1111", ReceiptNo = "RCP-00000001", PaidAt = new DateTime(2026, 12, 1)
            },
            new Payment
            {
                SubscriberNo = "12", BillType = "Elektrik", Amount = 120m,
                CardLast4 = "2222", ReceiptNo = "RCP-00000002", PaidAt = new DateTime(2026, 12, 3)
            },
            new Payment
            {
                SubscriberNo = "0012", BillType = "Doğalgaz", Amount = 1580m,
                CardLast4 = "0042", ReceiptNo = duplicate ? "RCP-00000001" : "RCP-00000003",
                PaidAt = new DateTime(2026, 12, 2)
            });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task PreviewByPaymentIdServesInlinePdf()
    {
        await SeedPaymentsAsync();
        await using var db = OpenDatabase();
        var payment = await db.Payments.SingleAsync(p => p.ReceiptNo == "RCP-00000002");

        using var response = await Client.GetAsync($"/Payment/Receipt/{payment.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("inline", response.Content.Headers.ContentDisposition?.DispositionType);
        using var pdf = PdfDocument.Open(await response.Content.ReadAsByteArrayAsync());
        Assert.Contains(payment.ReceiptNo, pdf.GetPage(1).Text);
    }

    [Fact]
    public async Task DownloadByReceiptNumberReturnsMatchingPdfAndFilename()
    {
        await SeedPaymentsAsync();

        using var response = await Client.GetAsync("/Payment/DownloadReceipt?receiptNo=RCP-00000003");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var headers = response.Content.Headers;
        Assert.Equal("application/pdf", headers.ContentType?.MediaType);
        Assert.Equal("attachment", headers.ContentDisposition?.DispositionType);
        Assert.Equal("Makbuz-RCP-00000003.pdf", headers.ContentDisposition?.FileNameStar);
        using var pdf = PdfDocument.Open(await response.Content.ReadAsByteArrayAsync());
        Assert.Contains("RCP-00000003", pdf.GetPage(1).Text);
        Assert.Contains("1.580,00 TL", pdf.GetPage(1).Text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?receiptNo=")]
    [InlineData("?receiptNo=..%2Ffile")]
    [InlineData("?receiptNo=RCP-ffffffff")]
    public async Task MissingInvalidOrUnknownReceiptReturnsNotFound(string query)
    {
        await SeedPaymentsAsync();

        using var download = await Client.GetAsync("/Payment/DownloadReceipt" + query);
        using var success = await Client.GetAsync("/Payment/Success" + query);

        Assert.Equal(HttpStatusCode.NotFound, download.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, success.StatusCode);
    }

    [Fact]
    public async Task AmbiguousReceiptCannotBeDownloadedOrShownAsSuccessful()
    {
        await SeedPaymentsAsync(duplicate: true);

        using var download = await Client.GetAsync("/Payment/DownloadReceipt?receiptNo=RCP-00000001");
        using var success = await Client.GetAsync("/Payment/Success?receiptNo=RCP-00000001");

        Assert.Equal(HttpStatusCode.NotFound, download.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, success.StatusCode);
    }

    [Fact]
    public async Task RefreshingSuccessShowsTheCorrectPaymentWithoutCreatingAnother()
    {
        await SeedPaymentsAsync();
        const string url = "/Payment/Success?receiptNo=RCP-00000003";

        await Client.GetStringAsync(url);
        var html = WebUtility.HtmlDecode(await Client.GetStringAsync(url));

        Assert.Contains("RCP-00000003", html);
        Assert.Contains("Doğalgaz", html);
        Assert.Contains("1.580,00 TL", html);
        Assert.Contains("**** **** **** 0042", html);
        Assert.Contains("/Payment/DownloadReceipt?receiptNo=RCP-00000003", html);
        Assert.Empty(Provider.Requests);
        await using var db = OpenDatabase();
        Assert.Equal(3, await db.Payments.CountAsync());
    }

    [Theory]
    [InlineData("", "RCP-00000002,RCP-00000003,RCP-00000001")]
    [InlineData("?subscriberNo=%20%20&billType=", "RCP-00000002,RCP-00000003,RCP-00000001")]
    [InlineData("?subscriberNo=0012", "RCP-00000003,RCP-00000001")]
    [InlineData("?subscriberNo=12", "RCP-00000002")]
    [InlineData("?billType=Elektrik", "RCP-00000002,RCP-00000001")]
    [InlineData("?billType=Do%C4%9Falgaz", "RCP-00000003")]
    [InlineData("?subscriberNo=%200012%20&billType=Elektrik", "RCP-00000001")]
    [InlineData("?subscriberNo=12&billType=Do%C4%9Falgaz", "")]
    public async Task HistoryListsExactlyTheMatchingReceiptsNewestFirst(string query, string expected)
    {
        await SeedPaymentsAsync();

        var html = WebUtility.HtmlDecode(await Client.GetStringAsync("/Payment/History" + query));

        var receipts = Regex.Matches(html, @"DownloadReceipt\?receiptNo=(RCP-\d+)")
            .Select(match => match.Groups[1].Value).ToArray();
        Assert.Equal(expected.Split(',', StringSplitOptions.RemoveEmptyEntries), receipts);
        Assert.Contains($">{receipts.Length} ödeme</span>", html);
        if (receipts.Length == 0)
            Assert.Contains("Aramanıza uygun ödeme bulunamadı.", html);
    }

    [Fact]
    public async Task EmptyHistoryShowsTheFirstPaymentPrompt()
    {
        var html = WebUtility.HtmlDecode(await Client.GetStringAsync("/Payment/History"));

        Assert.Contains("Henüz ödemeniz yok", html);
        Assert.DoesNotContain("Aramanıza uygun ödeme bulunamadı.", html);
    }
}
