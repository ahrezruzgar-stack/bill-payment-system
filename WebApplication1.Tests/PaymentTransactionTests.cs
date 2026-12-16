using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;

namespace WebApplication1.Tests;

public class PaymentTransactionTests : PaymentTestApp
{
    public PaymentTransactionTests()
    {
        Provider.Bills.Add(new() { SubscriberNo = "001221", Type = "Elektrik", Amount = 350.75m });
    }

    [Fact]
    public async Task PayPageIgnoresQueryAmountAndSubmissionRechecksCurrentBill()
    {
        var html = await Client.GetStringAsync("/Payment/Pay?subscriberNo=001221&billType=Elektrik&amount=1");
        Assert.Contains("350,75 TL", html);

        Provider.Bills[0].Amount = 400m;
        using var response = await Client.PostAsync("/Payment/Pay", new FormUrlEncodedContent(ValidForm()));
        Assert.Equal(new[] { "GET /api/bills/001221", "GET /api/bills/001221" }, Provider.Requests);
        await AssertRejectedAsync(response, "Fatura veya tutar doğrulanamadı. Lütfen tekrar sorgulayın.");
    }

    [Theory]
    [InlineData("amount")]
    [InlineData("type")]
    [InlineData("subscriber")]
    [InlineData("paid")]
    [InlineData("missing")]
    [InlineData("timeout")]
    [InlineData("ambiguous")]
    public async Task UnverifiedBillStopsBeforeMarkPaid(string scenario)
    {
        var form = ValidForm();
        switch (scenario)
        {
            case "amount": form["amount"] = "1"; break;
            case "type": form["billType"] = "Su"; break;
            case "subscriber": Provider.Bills[0].SubscriberNo = "1221"; break;
            case "paid": Provider.Bills[0].IsPaid = true; break;
            case "missing": Provider.Status = HttpStatusCode.NotFound; break;
            case "timeout": Provider.SimulateTimeout = true; break;
            case "ambiguous": Provider.Bills.Add(Provider.Bills[0]); break;
        }

        using var response = await Client.PostAsync("/Payment/Pay", new FormUrlEncodedContent(form));
        Assert.Equal("GET /api/bills/001221", Assert.Single(Provider.Requests));
        await AssertRejectedAsync(response, "Fatura veya tutar doğrulanamadı. Lütfen tekrar sorgulayın.");
    }

    private const string CardError = "Kart numarası geçersiz.";
    private const string ExpiryError = "Geçerli bir son kullanma tarihi giriniz.";
    private const string CvvError = "CVV 3 rakamdan oluşmalıdır.";

    private static Dictionary<string, string> ValidForm() => new()
    {
        ["subscriberNo"] = "001221",
        ["billType"] = "Elektrik",
        ["amount"] = 350.75m.ToString(CultureInfo.CurrentCulture),
        ["cardNumber"] = "4111111111111111",
        ["expiry"] = "12/99",
        ["cvv"] = "001"
    };

    [Theory]
    [InlineData("4111111111111111")]
    [InlineData("4111 1111 1111 1111")]
    [InlineData("4111-1111-1111-1111")]
    public async Task SuccessfulPaymentCommitsOneRowAndRedirectsToItsReceipt(string card)
    {
        var form = ValidForm();
        form["cardNumber"] = card;

        using var response = await Client.PostAsync("/Payment/Pay", new FormUrlEncodedContent(form));

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal(new[] { "GET /api/bills/001221", "POST /api/bills/001221/mark-paid" }, Provider.Requests);
        Assert.True(Provider.SawPendingPayment);
        await using var db = OpenDatabase();
        var payment = Assert.Single(await db.Payments.ToListAsync());
        Assert.Equal("001221", payment.SubscriberNo);
        Assert.Equal("Elektrik", payment.BillType);
        Assert.Equal(350.75m, payment.Amount);
        Assert.Equal("1111", payment.CardLast4);
        Assert.Matches("^RCP-[0-9a-f]{8}$", payment.ReceiptNo);
        Assert.Equal($"/Payment/Receipt/{payment.Id}", response.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProviderErrorOrConnectionExceptionRollsBackTheInsertedPayment(bool disconnect)
    {
        Provider.DisconnectOnPost = disconnect;
        Provider.PostStatus = HttpStatusCode.ServiceUnavailable;

        using var response = await Client.PostAsync("/Payment/Pay", new FormUrlEncodedContent(ValidForm()));

        Assert.Equal(new[] { "GET /api/bills/001221", "POST /api/bills/001221/mark-paid" }, Provider.Requests);
        Assert.True(Provider.SawPendingPayment);
        await AssertRejectedAsync(response, "Ödeme sırasında hata oluştu.");
    }

    [Theory]
    [InlineData("cardNumber", "", CardError)]
    [InlineData("expiry", "", ExpiryError)]
    [InlineData("cvv", "", CvvError)]
    [InlineData("cardNumber", "4111111111111112", CardError)]
    [InlineData("cardNumber", "invalid", CardError)]
    [InlineData("expiry", "13/26", ExpiryError)]
    [InlineData("expiry", "1126", ExpiryError)]
    [InlineData("cvv", "12", CvvError)]
    [InlineData("cvv", "12x", CvvError)]
    public async Task InvalidCardDetailsStopBeforeProviderCall(string field, string value, string error)
    {
        var form = ValidForm();
        form[field] = value;

        using var response = await Client.PostAsync("/Payment/Pay", new FormUrlEncodedContent(form));

        Assert.Empty(Provider.Requests);
        await AssertRejectedAsync(response, error);
    }

    [Fact]
    public async Task ValidFirstExpiryCannotHideASecondExpiredValue()
    {
        var form = ValidForm().ToList();
        form.Add(new("expiry", "01/00"));

        using var response = await Client.PostAsync("/Payment/Pay", new FormUrlEncodedContent(form));

        Assert.Empty(Provider.Requests);
        await AssertRejectedAsync(response, ExpiryError);
    }

    [Fact]
    public async Task PreviousMonthIsRejectedEvenWithoutBrowserValidation()
    {
        var form = ValidForm();
        form["expiry"] = DateTime.Today.AddMonths(-1).ToString("MM/yy", CultureInfo.InvariantCulture);

        using var response = await Client.PostAsync("/Payment/Pay", new FormUrlEncodedContent(form));

        Assert.Empty(Provider.Requests);
        await AssertRejectedAsync(response, "Kartınızın son kullanma tarihi geçmiştir.");
    }

    [Theory]
    [InlineData("cardNumber", false, CardError)]
    [InlineData("cardNumber", true, CardError)]
    [InlineData("expiry", false, ExpiryError)]
    [InlineData("expiry", true, ExpiryError)]
    [InlineData("cvv", false, CvvError)]
    [InlineData("cvv", true, CvvError)]
    public async Task MissingOrDuplicateSensitiveFieldsAreRejected(string field, bool duplicate, string error)
    {
        var form = ValidForm().ToList();
        if (duplicate)
            form.Add(form.Single(pair => pair.Key == field));
        else
            form.RemoveAll(pair => pair.Key == field);

        using var response = await Client.PostAsync("/Payment/Pay", new FormUrlEncodedContent(form));

        Assert.Empty(Provider.Requests);
        await AssertRejectedAsync(response, error);
    }

    private async Task AssertRejectedAsync(HttpResponseMessage response, string error)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        // Match the rendered alert, since the script also contains error strings.
        Assert.Contains($">{error}</div>", html);
        await using var db = OpenDatabase();
        Assert.Empty(await db.Payments.ToListAsync());
    }
}
