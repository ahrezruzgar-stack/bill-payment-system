using System.Net;
using WebApplication1.Models;

namespace WebApplication1.Tests;

public class BillControllerTests : PaymentTestApp
{
    private const string NoBills = "Bu abone numarasına ait ödenmemiş fatura bulunamadı.";
    private const string Unavailable = "Fatura servisine şu anda ulaşılamıyor. Lütfen daha sonra tekrar deneyiniz.";

    [Fact]
    public async Task SuccessfulLookupDisplaysBillAndPaymentLink()
    {
        Provider.Bills.Add(new Bill { SubscriberNo = "0012", Type = "Doğalgaz", Amount = 350.75m });

        var html = await SearchAsync();

        Assert.Contains("Doğalgaz", html);
        Assert.Contains("350,75 TL", html);
        Assert.Contains("/Payment/Pay?", html);
        Assert.Contains("amount=350.75", html);
        Assert.DoesNotContain("alert alert-", html);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.NoContent)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task EmptyResultOrNotFoundDisplaysNoUnpaidBills(HttpStatusCode status)
    {
        Provider.Status = status;

        var html = await SearchAsync();

        Assert.Contains("alert alert-info", html);
        Assert.Contains(NoBills, html);
        Assert.DoesNotContain(Unavailable, html);
        Assert.DoesNotContain("/Payment/Pay?", html);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task UnsuccessfulProviderResponseDisplaysServiceAlert(HttpStatusCode status)
    {
        Provider.Status = status;

        AssertUnavailable(await SearchAsync());
    }

    [Fact]
    public async Task ConnectionFailureDisplaysServiceAlert()
    {
        Provider.Disconnect = true;

        AssertUnavailable(await SearchAsync());
    }

    [Fact]
    public async Task ProviderTimeoutDisplaysServiceAlert()
    {
        Provider.SimulateTimeout = true;

        AssertUnavailable(await SearchAsync());
    }

    private async Task<string> SearchAsync()
    {
        var html = await Client.GetStringAsync("/Bill?subscriberNo=0012");
        Assert.Equal("GET /api/bills/0012", Assert.Single(Provider.Requests));
        return WebUtility.HtmlDecode(html);
    }

    private static void AssertUnavailable(string html)
    {
        Assert.Contains("alert alert-danger", html);
        Assert.Contains(Unavailable, html);
        Assert.DoesNotContain(NoBills, html);
        Assert.DoesNotContain("/Payment/Pay?", html);
    }
}
