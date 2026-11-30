using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Student_Management.Data;
using Student_Management.Models;
using Student_Management.ViewModels;

namespace Student_Management.Controllers;

[Authorize(Roles = "Student")]
public class StudentTuitionController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<IdentityUser> _userManager;

    public StudentTuitionController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(string? status)
    {
        var student = await GetCurrentStudentAsync();
        if (student == null) return Forbid();

        var query = _context.TuitionInvoices
            .Where(invoice => invoice.StudentId == student.Id)
            .Include(invoice => invoice.Student)
            .Include(invoice => invoice.Payments)
            .AsNoTracking();
        query = ApplyStatusFilter(query, status);

        return View(new StudentTuitionIndexViewModel
        {
            Status = status,
            Invoices = await query.OrderByDescending(invoice => invoice.CreatedAt).ToListAsync()
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int? id)
    {
        var invoice = await GetOwnedInvoiceAsync(id, includePayments: true);
        if (invoice == null) return NotFound();
        return View(invoice);
    }

    [HttpGet]
    public async Task<IActionResult> Payment(int? id)
    {
        var invoice = await GetOwnedInvoiceAsync(id, includePayments: false);
        if (invoice == null) return NotFound();
        if (invoice.RemainingAmount <= 0)
        {
            TempData["ErrorMessage"] = "This tuition invoice has already been paid in full.";
            return RedirectToAction(nameof(Details), new { id = invoice.Id });
        }

        return View(ToPaymentViewModel(invoice));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Payment(int id, StudentTuitionPaymentViewModel model)
    {
        if (id != model.InvoiceId) return NotFound();

        await using var transaction = await _context.Database.BeginTransactionAsync();
        var invoice = await _context.TuitionInvoices
            .Include(item => item.Student)
            .FirstOrDefaultAsync(item => item.Id == id);
        var student = await GetCurrentStudentAsync();
        if (invoice == null || student == null || invoice.StudentId != student.Id) return NotFound();

        if (invoice.RemainingAmount <= 0)
            ModelState.AddModelError(string.Empty, "This tuition invoice has already been paid in full.");
        else if (model.Amount > invoice.RemainingAmount)
            ModelState.AddModelError(nameof(model.Amount), "Payment cannot exceed the remaining amount.");

        if (!ModelState.IsValid)
        {
            await transaction.RollbackAsync();
            return View(ToPaymentViewModel(invoice, model));
        }

        var amount = model.Amount;
        invoice.PaidAmount += amount;
        _context.TuitionPayments.Add(new TuitionPayment
        {
            InvoiceId = invoice.Id,
            Amount = amount,
            PaidAt = DateTime.UtcNow,
            PaymentMethod = model.PaymentMethod.Trim(),
            Note = model.Note?.Trim()
        });
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["StatusMessage"] = "Tuition payment recorded successfully.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<Student?> GetCurrentStudentAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        var email = user?.Email ?? User.Identity?.Name;
        return await _context.Students.FirstOrDefaultAsync(student =>
            (user != null && student.UserId == user.Id) ||
            (student.UserId == null && email != null && student.Email == email));
    }

    private async Task<TuitionInvoice?> GetOwnedInvoiceAsync(int? id, bool includePayments)
    {
        if (!id.HasValue) return null;
        var student = await GetCurrentStudentAsync();
        if (student == null) return null;

        IQueryable<TuitionInvoice> query = _context.TuitionInvoices
            .Where(invoice => invoice.Id == id.Value && invoice.StudentId == student.Id)
            .Include(invoice => invoice.Student);
        if (includePayments) query = query.Include(invoice => invoice.Payments.OrderByDescending(payment => payment.PaidAt));
        return await query.FirstOrDefaultAsync();
    }

    private static IQueryable<TuitionInvoice> ApplyStatusFilter(IQueryable<TuitionInvoice> query, string? status) =>
        status switch
        {
            "Unpaid" => query.Where(invoice => invoice.PaidAmount <= 0),
            "Partial" => query.Where(invoice => invoice.PaidAmount > 0 && invoice.PaidAmount < invoice.TotalAmount),
            "Paid" => query.Where(invoice => invoice.PaidAmount >= invoice.TotalAmount),
            _ => query
        };

    private static StudentTuitionPaymentViewModel ToPaymentViewModel(TuitionInvoice invoice, StudentTuitionPaymentViewModel? submitted = null) => new()
    {
        InvoiceId = invoice.Id,
        StudentName = invoice.Student?.FullName ?? string.Empty,
        TermName = invoice.TermName,
        TotalAmount = invoice.TotalAmount,
        PaidAmount = invoice.PaidAmount,
        RemainingAmount = invoice.RemainingAmount,
        Amount = submitted?.Amount ?? invoice.RemainingAmount,
        PaymentMethod = submitted?.PaymentMethod ?? "Bank transfer",
        Note = submitted?.Note
    };
}
