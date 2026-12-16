using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using UglyToad.PdfPig;

namespace WebApplication1.Tests;

public class LocalizationTests : PaymentTestApp
{
    private async Task<HttpResponseMessage> ChangeLanguage(string culture, string returnUrl)
    {
        var page = await Client.GetAsync("/");
        var html = await page.Content.ReadAsStringAsync();
        Assert.Contains("/Home/Language", html);
        var token = Regex.Match(html, @"name=""__RequestVerificationToken""[^>]+value=""([^""]+)""");
        Assert.True(token.Success);
        var cookie = page.Headers.GetValues("Set-Cookie").Single(x => x.Contains("Antiforgery"));
        Client.DefaultRequestHeaders.Remove("Cookie");
        Client.DefaultRequestHeaders.Add("Cookie", cookie.Split(';')[0]);
        var response = await Client.PostAsync("/Home/Language", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token.Groups[1].Value,
                ["culture"] = culture,
                ["returnUrl"] = returnUrl
            }));
        if (response.StatusCode == HttpStatusCode.Found)
        {
            var selection = response.Headers.GetValues("Set-Cookie").Single(x => x.StartsWith(".AspNetCore.Culture="));
            Client.DefaultRequestHeaders.Remove("Cookie");
            Client.DefaultRequestHeaders.Add("Cookie", selection.Split(';')[0]);
        }
        return response;
    }

    [Theory]
    [InlineData("de-DE", "/")]
    [InlineData("en-US", "https://example.org/")]
    public async Task RejectsUnsupportedLanguageOrExternalRedirect(string language, string url)
    {
        using var response = await ChangeLanguage(language, url);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task MenuCookiePersistsAcrossPagesAndCanSwitchBack()
    {
        Client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US");
        Assert.Contains("Hoş Geldiniz", WebUtility.HtmlDecode(await Client.GetStringAsync("/")));
        const string lookup = "/Bill?subscriberNo=1001";
        Provider.Bills.Add(new() { SubscriberNo = "1001", Type = "Elektrik", Amount = 350.75m });
        using var response = await ChangeLanguage("en-US", lookup);
        Assert.Equal(lookup, response.Headers.Location?.OriginalString);
        Assert.Contains("Welcome to Payora", await Client.GetStringAsync("/"));
        var bills = await Client.GetStringAsync(lookup);
        Assert.Contains("Electricity", bills);
        Assert.Contains("350.75 TRY", bills);
        Assert.Contains("billType=Elektrik", bills);
        Assert.Contains("No payments yet", await Client.GetStringAsync("/Payment/History"));
        using var reset = await ChangeLanguage("tr-TR", lookup);
        Assert.Contains("350,75 TL", await Client.GetStringAsync(lookup));
    }

    [Fact]
    public async Task EnglishFormRejectsInvalidCardAndTamperedAmountThenPaysVerifiedBill()
    {
        using var change = await ChangeLanguage("en-US", "/");
        Provider.Bills.Add(new() { SubscriberNo = "1001", Type = "Elektrik", Amount = 350.75m });
        var page = await Client.GetStringAsync("/Payment/Pay?subscriberNo=1001&billType=Elektrik&amount=1");
        Assert.Contains("Complete payment", page);
        Assert.Contains("Enter a valid expiry date.", page);
        Assert.Contains(@"name=""amount"" value=""350.75""", page);
        var form = new Dictionary<string, string>
        {
            ["subscriberNo"] = "1001", ["billType"] = "Elektrik", ["amount"] = "1",
            ["cardNumber"] = "123", ["expiry"] = "12/99", ["cvv"] = "001"
        };
        using var invalid = await Client.PostAsync("/Payment/Pay", new FormUrlEncodedContent(form));
        Assert.Contains("Invalid card number.", await invalid.Content.ReadAsStringAsync());
        form["cardNumber"] = "4111111111111111";
        using var mismatch = await Client.PostAsync("/Payment/Pay", new FormUrlEncodedContent(form));
        Assert.Contains("could not verify the bill or amount", await mismatch.Content.ReadAsStringAsync());
        Assert.DoesNotContain(Provider.Requests, r => r.StartsWith("POST"));
        form["amount"] = "350.75";
        using var paid = await Client.PostAsync("/Payment/Pay", new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.Found, paid.StatusCode);
        await using var db = OpenDatabase();
        var payment = await db.Payments.SingleAsync();
        Assert.Equal(350.75m, payment.Amount);
        Assert.Equal("Elektrik", payment.BillType);
    }

    [Fact]
    public async Task SamePaymentUsesCurrentLanguageForHistorySuccessAndBothPdfRoutes()
    {
        await using var db = OpenDatabase();
        var payment = db.Payments.Add(new()
        {
            SubscriberNo = "0012", BillType = "Doğalgaz", Amount = 1580.50m, CardLast4 = "0042",
            ReceiptNo = "RCP-12345678", PaidAt = new DateTime(2026, 12, 15, 14, 38, 26)
        }).Entity;
        await db.SaveChangesAsync();
        foreach (var english in new[] { false, true })
        {
            if (english)
            {
                using var change = await ChangeLanguage("en-US", "/Payment/History");
                Assert.Equal(HttpStatusCode.Found, change.StatusCode);
            }
            var amount = english ? "1,580.50 TRY" : "1.580,50 TL";
            var date = english ? "12/15/2026" : "15.12.2026";
            var type = english ? "Natural gas" : "Doğalgaz";
            foreach (var url in new[] { "/Payment/History?billType=Do%C4%9Falgaz", "/Payment/Success?receiptNo=" + payment.ReceiptNo })
            {
                var html = WebUtility.HtmlDecode(await Client.GetStringAsync(url));
                Assert.Contains(amount, html);
                Assert.Contains(date, html);
                Assert.Contains(type, html);
                Assert.Contains(payment.ReceiptNo, html);
            }
            foreach (var url in new[] { "/Payment/Receipt/" + payment.Id, "/Payment/DownloadReceipt?receiptNo=" + payment.ReceiptNo })
            {
                using var response = await Client.GetAsync(url);
                using var pdf = PdfDocument.Open(await response.Content.ReadAsByteArrayAsync());
                var text = pdf.GetPage(1).Text;
                Assert.Contains(english ? "PAYMENT RECEIPT" : "ÖDEME MAKBUZU", text);
                Assert.Contains(type, text);
                Assert.Contains(date, text);
                Assert.Contains(amount, text);
                Assert.Contains(payment.ReceiptNo, text);
            }
        }
        var saved = await db.Payments.AsNoTracking().SingleAsync();
        Assert.Equal(1580.50m, saved.Amount);
        Assert.Equal("Doğalgaz", saved.BillType);
        Assert.Equal(payment.Id, saved.Id);
    }
}
