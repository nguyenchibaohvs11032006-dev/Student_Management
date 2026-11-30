using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Student_Management.Data;
using Student_Management.Models;

namespace Student_Management.Controllers;

[Authorize(Roles = "Admin")]
public class StudentsController : Controller
{
    private readonly ApplicationDbContext _context;
    public StudentsController(ApplicationDbContext context) => _context = context;

    public async Task<IActionResult> Index(string? search)
    {
        IQueryable<Student> query = _context.Students.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(student => student.StudentCode.Contains(search) || student.FullName.Contains(search) || student.Email.Contains(search));
        ViewBag.Search = search;
        return View(await query.OrderBy(student => student.FullName).ToListAsync());
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var student = await _context.Students.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id);
        return student == null ? NotFound() : View(student);
    }

    [HttpGet] public IActionResult Create() => View(new Student());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Student student)
    {
        if (!ModelState.IsValid) return View(student);
        _context.Add(student); await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Student created successfully."; return RedirectToAction(nameof(Index));
    }

    [HttpGet] public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var student = await _context.Students.FindAsync(id); return student == null ? NotFound() : View(student);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Student student)
    {
        if (id != student.Id) return NotFound();
        if (!ModelState.IsValid) return View(student);
        try { _context.Update(student); await _context.SaveChangesAsync(); TempData["StatusMessage"] = "Student updated successfully."; }
        catch (DbUpdateConcurrencyException)
        {
            if (!await _context.Students.AnyAsync(item => item.Id == id)) return NotFound();
            throw;
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet] public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var student = await _context.Students.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id); return student == null ? NotFound() : View(student);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var student = await _context.Students.FindAsync(id); if (student != null) { _context.Students.Remove(student); await _context.SaveChangesAsync(); }
        TempData["StatusMessage"] = "Student deleted successfully."; return RedirectToAction(nameof(Index));
    }
}
