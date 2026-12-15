using Microsoft.AspNetCore.Mvc;
using WebApplication1.Data;
using WebApplication1.Models;
using WebApplication1.Services;
using Microsoft.EntityFrameworkCore;

namespace WebApplication1.Controllers;

public class PaymentController : Controller
{
    private readonly AppDbContext _db;
    private readonly CardValidator _validator;
    private readonly HttpClient _http;
    private readonly ReceiptService _receipts;

    public PaymentController(AppDbContext db, CardValidator validator,
                             IHttpClientFactory factory, ReceiptService receipts)
    {
        _db = db;
        _validator = validator;
        _http = factory.CreateClient("mock");
        _receipts = receipts;
    }

    [HttpGet]
    public IActionResult Pay(string subscriberNo, string billType, decimal amount)
    {
        ViewBag.SubscriberNo = subscriberNo;
        ViewBag.BillType = billType;
        ViewBag.Amount = amount;
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Pay(string subscriberNo, string billType, decimal amount,
                                         [FromForm] string? cardNumber, [FromForm] string? expiry, [FromForm] string? cvv)
    {
        var digits = (cardNumber ?? "").Replace(" ", "").Replace("-", "");
        var error = _validator.Validate(digits, expiry, cvv);

        if (error != null)
        {
            ViewBag.Error = error;
            ViewBag.SubscriberNo = subscriberNo;
            ViewBag.BillType = billType;
            ViewBag.Amount = amount;
            return View();
        }
        var alreadyPaid = await _db.Payments
    .AnyAsync(p => p.SubscriberNo == subscriberNo && p.BillType == billType);

        using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var payment = new Payment
            {
                SubscriberNo = subscriberNo,
                BillType = billType,
                Amount = amount,
                CardLast4 = digits.Substring(digits.Length - 4),
                PaidAt = DateTime.Now,
                ReceiptNo = "RCP-" + Guid.NewGuid().ToString("N")[..8]
            };

            _db.Payments.Add(payment);
            await _db.SaveChangesAsync();
          

           var response = await _http.PostAsync($"/api/bills/{subscriberNo}/mark-paid", null);
if (!response.IsSuccessStatusCode)
    throw new Exception("Fatura servisi onaylamadı");
                await tx.CommitAsync();
            return RedirectToAction("Receipt", new { id = payment.Id });
        }
        catch
        {
            await tx.RollbackAsync();
            ViewBag.Error = "Ödeme sırasında hata oluştu.";
            ViewBag.SubscriberNo = subscriberNo;
            ViewBag.BillType = billType;
            ViewBag.Amount = amount;
            return View();
        }
    }

    public async Task<IActionResult> Receipt(int id)
    {
        var payment = await _db.Payments.FindAsync(id);
        if (payment == null) return NotFound();

        var pdf = _receipts.Create(payment);
        return File(pdf, "application/pdf");
    }
    public async Task<IActionResult> History()
    {
        var payment = await _db.Payments
        .OrderByDescending(p => p.PaidAt)
        .ToListAsync();
        return View(payment);  
    }
}
