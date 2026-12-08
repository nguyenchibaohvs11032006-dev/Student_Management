using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Student_Management.Data;
using Student_Management.Models;
using Student_Management.Services;
using Student_Management.ViewModels;

namespace Student_Management.Controllers;

[Authorize(Roles = "Admin")]
public class TuitionController : Controller
{
    private const decimal DefaultPricePerCredit = 100000m;
    private readonly ApplicationDbContext _context;
    private readonly ITuitionService _tuitionService;

    public TuitionController(ApplicationDbContext context, ITuitionService tuitionService)
    {
        _context = context;
        _tuitionService = tuitionService;
    }

    public async Task<IActionResult> Index(string? search, string? termName, string? status)
    {
        var query = _context.TuitionInvoices
            .Include(invoice => invoice.Student)
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(invoice => invoice.Student!.StudentCode.Contains(search) || invoice.Student.FullName.Contains(search));
        if (!string.IsNullOrWhiteSpace(termName))
            query = query.Where(invoice => invoice.TermName == termName);
        if (!string.IsNullOrWhiteSpace(status))
            query = status == "Unpaid"
                ? query.Where(invoice => invoice.PaidAmount <= 0)
                : status == "Paid"
                    ? query.Where(invoice => invoice.PaidAmount >= invoice.TotalAmount)
                    : query.Where(invoice => invoice.PaidAmount > 0 && invoice.PaidAmount < invoice.TotalAmount);

        var invoices = await query.OrderByDescending(invoice => invoice.CreatedAt).ToListAsync();
        var model = new TuitionIndexViewModel { Search = search, TermName = termName, Status = status, Invoices = invoices };
        ViewBag.TermNames = await _context.TuitionInvoices.Select(invoice => invoice.TermName).Distinct().OrderBy(term => term).ToListAsync();
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var model = new TuitionCreateViewModel { PricePerCredit = DefaultPricePerCredit };
        await LoadCreateOptionsAsync(model);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TuitionCreateViewModel model)
    {
        await LoadCourseSuggestionAsync(model);
        if (model.TotalAmount <= 0 && model.SuggestedAmount > 0)
            model.TotalAmount = model.SuggestedAmount;

        if (await _context.TuitionInvoices.AnyAsync(invoice => invoice.StudentId == model.StudentId && invoice.TermName == model.TermName))
            ModelState.AddModelError(nameof(model.TermName), "An invoice already exists for this student and term.");
        if (!ModelState.IsValid)
        {
            await LoadCreateOptionsAsync(model);
            return View(model);
        }

        _context.TuitionInvoices.Add(new TuitionInvoice
        {
            StudentId = model.StudentId,
            TermName = model.TermName.Trim(),
            TotalAmount = model.TotalAmount,
            DueDate = model.DueDate,
            Note = model.Note?.Trim()
        });
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Tuition invoice created successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var invoice = await _context.TuitionInvoices
            .Include(item => item.Student)
            .Include(item => item.Payments.OrderByDescending(payment => payment.PaidAt))
            .FirstOrDefaultAsync(item => item.Id == id);
        return invoice == null ? NotFound() : View(invoice);
    }

    [HttpGet]
    public async Task<IActionResult> Payment(int? id)
    {
        if (id == null) return NotFound();
        var invoice = await _context.TuitionInvoices.Include(item => item.Student).AsNoTracking().FirstOrDefaultAsync(item => item.Id == id);
        if (invoice == null) return NotFound();
        return View(ToPaymentViewModel(invoice));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Payment(int id, TuitionPaymentViewModel model)
    {
        if (id != model.InvoiceId) return NotFound();
        var invoice = await _context.TuitionInvoices.Include(item => item.Student).FirstOrDefaultAsync(item => item.Id == id);
        if (invoice == null) return NotFound();
        if (model.Amount > invoice.RemainingAmount)
            ModelState.AddModelError(nameof(model.Amount), "Payment cannot exceed the remaining amount.");
        if (!ModelState.IsValid) return View(ToPaymentViewModel(invoice, model));

        var result = await _tuitionService.AddPaymentAsync(
            invoice.Id,
            model.Amount,
            model.PaymentMethod,
            model.Note);
        if (!result.IsSuccessful)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage!);
            return View(ToPaymentViewModel(invoice, model));
        }

        TempData["StatusMessage"] = "Payment recorded successfully.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var invoice = await _context.TuitionInvoices.FindAsync(id);
        if (invoice != null)
        {
            _context.TuitionInvoices.Remove(invoice);
            await _context.SaveChangesAsync();
            TempData["StatusMessage"] = "Tuition invoice deleted successfully.";
        }
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadCreateOptionsAsync(TuitionCreateViewModel model)
    {
        model.Students = await _context.Students.OrderBy(student => student.FullName).ToListAsync();
        await LoadCourseSuggestionAsync(model);
    }

    private async Task LoadCourseSuggestionAsync(TuitionCreateViewModel model)
    {
        model.Courses = await _context.ClassEnrollments
            .Where(enrollment => enrollment.StudentId == model.StudentId)
            .SelectMany(enrollment => enrollment.Classroom!.Schedules)
            .Where(schedule => schedule.Course != null)
            .Select(schedule => schedule.Course!)
            .Distinct()
            .OrderBy(course => course.CourseCode)
            .Select(course => new TuitionCourseItemViewModel { CourseId = course.Id, CourseCode = course.CourseCode, CourseName = course.CourseName, Credits = course.Credits })
            .ToListAsync();
        model.SuggestedAmount = model.Courses.Sum(course => course.Credits) * (model.PricePerCredit > 0 ? model.PricePerCredit : DefaultPricePerCredit);
    }

    private static TuitionPaymentViewModel ToPaymentViewModel(TuitionInvoice invoice, TuitionPaymentViewModel? submitted = null) => new()
    {
        InvoiceId = invoice.Id,
        StudentName = invoice.Student?.FullName ?? string.Empty,
        TermName = invoice.TermName,
        TotalAmount = invoice.TotalAmount,
        PaidAmount = invoice.PaidAmount,
        RemainingAmount = invoice.RemainingAmount,
        Amount = submitted?.Amount ?? invoice.RemainingAmount,
        PaymentMethod = submitted?.PaymentMethod ?? "Cash",
        Note = submitted?.Note
    };
}
