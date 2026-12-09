using Microsoft.AspNetCore.Mvc;
using WebApplication1.Models;

namespace WebApplication1.Controllers;

public class BillController : Controller
{
    private readonly HttpClient _http;

    public BillController(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("mock");
    }

    public async Task<IActionResult> Index(string? subscriberNo)
    {
        var bills = new List<Bill>();
        if (!string.IsNullOrEmpty(subscriberNo))
        {
            try
            {
                var response = await _http.GetAsync($"/api/bills/{subscriberNo}");
                if (response.IsSuccessStatusCode)
                    bills = await response.Content.ReadFromJsonAsync<List<Bill>>() ?? new();
                else
                    ViewBag.Message = "Bu abone numarasına ait borç bulunamadı.";
            }
            catch (HttpRequestException)
            {
                ViewBag.Message = "Fatura servisine ulaşılamıyor.";
            }
        }
        ViewBag.SubscriberNo = subscriberNo;
        return View(bills);
    }
}