using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Student_Management.Data;
using Student_Management.Models;

namespace Student_Management.Controllers;

[Authorize(Roles = "Admin")]
public class CoursesController : Controller
{
    private readonly ApplicationDbContext _context;
    public CoursesController(ApplicationDbContext context) => _context = context;

    public async Task<IActionResult> Index(string? search)
    {
        IQueryable<Course> query = _context.Courses
            .Include(course => course.Lecturer)
            .Include(course => course.LecturerCourses).ThenInclude(item => item.Lecturer)
            .AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(course => course.CourseCode.Contains(search) || course.CourseName.Contains(search));
        ViewBag.Search = search;
        return View(await query.OrderBy(course => course.CourseCode).ToListAsync());
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound(); var course = await _context.Courses.Include(item => item.Lecturer).Include(item => item.LecturerCourses).ThenInclude(item => item.Lecturer).AsNoTracking().FirstOrDefaultAsync(item => item.Id == id); return course == null ? NotFound() : View(course);
    }

    [HttpGet] public async Task<IActionResult> Create() { await LoadLecturersAsync(); return View(new Course()); }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Course course)
    {
        if (!ModelState.IsValid) { await LoadLecturersAsync(course.LecturerId); return View(course); }
        _context.Add(course); await _context.SaveChangesAsync(); TempData["StatusMessage"] = "Course created successfully."; return RedirectToAction(nameof(Index));
    }

    [HttpGet] public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound(); var course = await _context.Courses.FindAsync(id); if (course == null) return NotFound(); await LoadLecturersAsync(course.LecturerId); return View(course);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Course course)
    {
        if (id != course.Id) return NotFound();
        if (!ModelState.IsValid) { await LoadLecturersAsync(course.LecturerId); return View(course); }
        try { _context.Update(course); await _context.SaveChangesAsync(); TempData["StatusMessage"] = "Course updated successfully."; }
        catch (DbUpdateConcurrencyException)
        {
            if (!await _context.Courses.AnyAsync(item => item.Id == id)) return NotFound();
            throw;
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet] public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound(); var course = await _context.Courses.Include(item => item.Lecturer).AsNoTracking().FirstOrDefaultAsync(item => item.Id == id); return course == null ? NotFound() : View(course);
    }
    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var course = await _context.Courses.FindAsync(id); if (course != null) { _context.Courses.Remove(course); await _context.SaveChangesAsync(); }
        TempData["StatusMessage"] = "Course deleted successfully."; return RedirectToAction(nameof(Index));
    }

    private async Task LoadLecturersAsync(int? selectedId = null)
    {
        var lecturers = await _context.Lecturers.OrderBy(lecturer => lecturer.FullName).ToListAsync();
        ViewBag.LecturerId = new SelectList(lecturers, "Id", "FullName", selectedId);
    }
}
