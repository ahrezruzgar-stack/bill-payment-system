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
    private readonly ILogger<PaymentController> _logger;

    public PaymentController(AppDbContext db, CardValidator validator,
                             IHttpClientFactory factory, ReceiptService receipts,
                             ILogger<PaymentController> logger)
    {
        _db = db;
        _validator = validator;
        _http = factory.CreateClient("mock");
        _receipts = receipts;
        _logger = logger;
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

    [HttpGet]
    public Task<IActionResult> Receipt(int id) => ReceiptFile(id, download: false);

    [HttpGet]
    public Task<IActionResult> DownloadReceipt(int id) => ReceiptFile(id, download: true);

    private async Task<IActionResult> ReceiptFile(int id, bool download)
    {
        var payment = await _db.Payments.FindAsync(id);
        if (payment == null) return NotFound();

        byte[] pdf;
        try
        {
            pdf = _receipts.Create(payment);
        }
        catch (Exception ex)
        {
            // QuestPDF exception messages can include text from the document.
            _logger.LogError("Receipt generation failed ({ErrorType}), trace {TraceId}",
                ex.GetType().Name, HttpContext.TraceIdentifier);
            Response.StatusCode = StatusCodes.Status500InternalServerError;
            return Content("Makbuz oluşturulamadı. Ödemeniz kayıtlıdır. Lütfen daha sonra Ödeme Geçmişi sayfasından tekrar deneyin.",
                "text/plain; charset=utf-8");
        }

        if (download)
        {
            var safeNumber = new string(payment.ReceiptNo
                .Where(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_').Take(80).ToArray());
            if (safeNumber.Length == 0) safeNumber = payment.Id.ToString();
            return File(pdf, "application/pdf", $"Makbuz-{safeNumber}.pdf");
        }

        Response.Headers.ContentDisposition = "inline";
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
