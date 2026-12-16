using Microsoft.Extensions.Localization;
using Microsoft.AspNetCore.Mvc;
using WebApplication1.Data;
using WebApplication1.Models;
using WebApplication1.Services;
using Microsoft.EntityFrameworkCore;

namespace WebApplication1.Controllers;

public class PaymentController : Controller
{
    private readonly IStringLocalizer<Shared> L;
    private readonly AppDbContext _db;
    private readonly CardValidator _validator;
    private readonly HttpClient _http;
    private readonly IReceiptService _receipts;
    private readonly ILogger<PaymentController> _logger;
    private readonly IWebHostEnvironment _environment;

    public PaymentController(
        IStringLocalizer<Shared> localizer,
        AppDbContext db,
        CardValidator validator,
        IHttpClientFactory factory,
        ReceiptService receipts,
        ILogger<PaymentController> logger,
        IWebHostEnvironment environment)
    {
        L = localizer;
        _db = db;
        _validator = validator;
        _http = factory.CreateClient("mock");
        _receipts = receipts;
        _logger = logger;
        _environment = environment;
    }

    private async Task<Bill?> FindUnpaidBillAsync(string subscriberNo, string billType)
    {
        if (string.IsNullOrEmpty(subscriberNo) || !subscriberNo.All(char.IsAsciiDigit))
            return null;

        try
        {
            using var response = await _http.GetAsync($"/api/bills/{subscriberNo}");
            if (response.StatusCode != System.Net.HttpStatusCode.OK)
                return null;

            var bills = await response.Content.ReadFromJsonAsync<List<Bill>>();
            // mark-paid identifies the bill by subscriber number alone.
            return bills is [{ IsPaid: false, Amount: > 0 } bill] &&
                bill.SubscriberNo == subscriberNo && bill.Type == billType ? bill : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    [HttpGet]
    public async Task<IActionResult> Pay(string subscriberNo, string billType)
    {
        var bill = await FindUnpaidBillAsync(subscriberNo, billType);
        if (bill == null)
            return BadRequest(L["InvalidBill"].Value);

        ViewBag.SubscriberNo = subscriberNo;
        ViewBag.BillType = billType;
        ViewBag.Amount = bill.Amount;
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Pay(
        string subscriberNo,
        string billType,
        decimal amount,
        [FromForm] string? cardNumber,
        [FromForm] string? expiry,
        [FromForm] string? cvv)
    {
        // Scalar model binding can silently select the first of several submitted values.
        var form = Request.HasFormContentType ? await Request.ReadFormAsync() : null;
        var expiryCount = form?[nameof(expiry)].Count ?? 0;

        if (form?[nameof(cardNumber)].Count != 1)
            cardNumber = null;
        if (expiryCount != 1)
            expiry = null;
        if (form?[nameof(cvv)].Count != 1)
            cvv = null;

        var digits = (cardNumber ?? "").Replace(" ", "").Replace("-", "");
        var error = _validator.Validate(digits, expiry, cvv, out var outcome);

        if (error == null && (!ModelState.IsValid || form?[nameof(amount)].Count != 1))
            error = L["InvalidPayment"].Value;

        if (_environment.IsDevelopment())
        {
            if (expiryCount > 1)
                outcome = ExpiryOutcome.Malformed;

            _logger.LogInformation(
                "Payment validation: trace={TraceId} expiry={ExpiryOutcome} allowed={Allowed} timestamp={Timestamp:O}",
                HttpContext.TraceIdentifier,
                outcome.ToString().ToLowerInvariant(),
                error == null,
                DateTimeOffset.UtcNow);
        }

        if (error != null)
        {
            ViewBag.Error = error;
            ViewBag.SubscriberNo = subscriberNo;
            ViewBag.BillType = billType;
            ViewBag.Amount = amount;
            return View();
        }

        var alreadyPaid = await _db.Payments.AnyAsync(
            p => p.SubscriberNo == subscriberNo && p.BillType == billType);

        if (alreadyPaid)
        {
            ViewBag.Error = L["AlreadyPaid"].Value;
            ViewBag.SubscriberNo = subscriberNo;
            ViewBag.BillType = billType;
            ViewBag.Amount = amount;
            return View();
        }

        var bill = await FindUnpaidBillAsync(subscriberNo, billType);
        if (bill == null || bill.Amount != amount)
        {
            ViewBag.Error = L["Mismatch"].Value;
            ViewBag.SubscriberNo = subscriberNo;
            ViewBag.BillType = billType;
            ViewBag.Amount = bill?.Amount ?? 0m;
            return View();
        }

        using var tx = await _db.Database.BeginTransactionAsync();

        try
        {
            var payment = new Payment
            {
                SubscriberNo = subscriberNo,
                BillType = billType,
                Amount = bill.Amount,
                CardLast4 = digits.Substring(digits.Length - 4),
                PaidAt = DateTime.Now,
                ReceiptNo = "RCP-" + Guid.NewGuid().ToString("N")[..8]
            };

            _db.Payments.Add(payment);
            await _db.SaveChangesAsync();

            using var response = await _http.PostAsync(
                $"/api/bills/{subscriberNo}/mark-paid", null);

            if (!response.IsSuccessStatusCode)
                throw new Exception("Fatura servisi onaylamadı");

            await tx.CommitAsync();
            return RedirectToAction("Receipt", new { id = payment.Id });
        }
        catch
        {
            await tx.RollbackAsync();

            ViewBag.Error = L["Failed"].Value;
            ViewBag.SubscriberNo = subscriberNo;
            ViewBag.BillType = billType;
            ViewBag.Amount = amount;
            return View();
        }
    }

    [HttpGet]
    public async Task<IActionResult> Receipt(int id)
    {
        var payment = await _db.Payments.FindAsync(id);
        return payment == null ? NotFound(L["ReceiptMissing"].Value) : ReceiptFile(payment, download: false);
    }

    [HttpGet]
    public async Task<IActionResult> Success(string receiptNo)
    {
        var payment = await FindByReceiptNoAsync(receiptNo);
        return payment == null ? NotFound(L["ReceiptMissing"].Value) : View(payment);
    }

    [HttpGet]
    public async Task<IActionResult> DownloadReceipt(string receiptNo)
    {
        var payment = await FindByReceiptNoAsync(receiptNo);
        return payment == null ? NotFound(L["ReceiptMissing"].Value) : ReceiptFile(payment, download: true);
    }

    private async Task<Payment?> FindByReceiptNoAsync(string? receiptNo)
    {
        if (string.IsNullOrWhiteSpace(receiptNo) ||
            receiptNo.Length > 80 ||
            receiptNo.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_'))
        {
            return null;
        }

        // ReceiptNo has no unique constraint. Never choose between ambiguous matches.
        var matches = await _db.Payments.AsNoTracking()
            .Where(p => p.ReceiptNo == receiptNo)
            .Take(2)
            .ToListAsync();

        return matches.Count == 1 ? matches[0] : null;
    }

    private IActionResult ReceiptFile(Payment payment, bool download)
    {
        byte[] pdf;

        try
        {
            pdf = _receipts.Create(payment);
        }
        catch (Exception ex)
        {
            // QuestPDF exception messages can include text from the document.
            _logger.LogError(
                "Receipt generation failed ({ErrorType}), trace {TraceId}",
                ex.GetType().Name,
                HttpContext.TraceIdentifier);

            Response.StatusCode = StatusCodes.Status500InternalServerError;

            return Content(
                L["PdfFailed"].Value,
                "text/plain; charset=utf-8");
        }

        if (download)
            return File(pdf, "application/pdf", $"{L["Receipt"]}-{payment.ReceiptNo}.pdf");

        Response.Headers.ContentDisposition = "inline";
        return File(pdf, "application/pdf");
    }

    [HttpGet]
    public async Task<IActionResult> History(
        string? subscriberNo = null,
        string? billType = null)
    {
        subscriberNo = subscriberNo?.Trim();
        billType = billType?.Trim();

        var history = _db.Payments.AsNoTracking();
        IQueryable<Payment> query = history;

        if (!string.IsNullOrEmpty(subscriberNo))
            query = query.Where(p => p.SubscriberNo == subscriberNo);

        if (!string.IsNullOrEmpty(billType))
            query = query.Where(p => p.BillType == billType);

        var payments = await query
            .OrderByDescending(p => p.PaidAt)
            .ToListAsync();

        ViewData["SubscriberNo"] = subscriberNo;
        ViewData["BillType"] = billType;
        ViewData["NoMatches"] =
            payments.Count == 0 &&
            (!string.IsNullOrEmpty(subscriberNo) ||
             !string.IsNullOrEmpty(billType)) &&
            await history.AnyAsync();

        return View(payments);
    }
}
