using System.Net;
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
                using var response = await _http.GetAsync($"/api/bills/{subscriberNo}");
                if (response.StatusCode is not (HttpStatusCode.NotFound or HttpStatusCode.NoContent))
                {
                    response.EnsureSuccessStatusCode();
                    bills = await response.Content.ReadFromJsonAsync<List<Bill>>() ?? new();
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
            {
                ViewBag.ServiceUnavailable = true;
            }
        }
        ViewBag.SubscriberNo = subscriberNo;
        return View(bills);
    }
}
