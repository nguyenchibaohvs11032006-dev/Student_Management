using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Student_Management.Data;
using Student_Management.Models;
using Student_Management.ViewModels;

namespace Student_Management.Controllers;

[Authorize(Roles = "Admin")]
public class LecturersController : Controller
{
    private readonly ApplicationDbContext _context;
    public LecturersController(ApplicationDbContext context) => _context = context;

    public async Task<IActionResult> Index(string? search)
    {
        IQueryable<Lecturer> query = _context.Lecturers
            .Include(lecturer => lecturer.DepartmentReference)
            .Include(lecturer => lecturer.LecturerCourses).ThenInclude(item => item.Course)
            .AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(lecturer => lecturer.LecturerCode.Contains(search) || lecturer.FullName.Contains(search) || lecturer.Email.Contains(search) || (lecturer.Department != null && lecturer.Department.Contains(search)) || (lecturer.DepartmentReference != null && lecturer.DepartmentReference.Name.Contains(search)));
        ViewBag.Search = search;
        return View(await query.OrderBy(lecturer => lecturer.FullName).ToListAsync());
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var lecturer = await _context.Lecturers
            .Include(item => item.DepartmentReference)
            .Include(item => item.Courses)
            .Include(item => item.LecturerCourses).ThenInclude(item => item.Course)
            .AsNoTracking().FirstOrDefaultAsync(item => item.Id == id);
        return lecturer == null ? NotFound() : View(lecturer);
    }

    [HttpGet]
    public async Task<IActionResult> Create() => View(await CreateFormModelAsync());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(LecturerFormViewModel model)
    {
        await ValidateSelectionsAsync(model);
        if (!ModelState.IsValid) { await LoadFormOptionsAsync(model); return View(model); }
        var lecturer = ToLecturer(model);
        _context.Lecturers.Add(lecturer);
        await _context.SaveChangesAsync();
        await SaveCourseAssignmentsAsync(lecturer.Id, model.CourseIds);
        TempData["StatusMessage"] = "Lecturer created successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var lecturer = await _context.Lecturers.Include(item => item.LecturerCourses).FirstOrDefaultAsync(item => item.Id == id);
        if (lecturer == null) return NotFound();
        var model = ToViewModel(lecturer);
        await LoadFormOptionsAsync(model);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, LecturerFormViewModel model)
    {
        if (id != model.Id) return NotFound();
        await ValidateSelectionsAsync(model);
        if (!ModelState.IsValid) { await LoadFormOptionsAsync(model); return View(model); }
        try
        {
            var lecturer = await _context.Lecturers.FindAsync(id);
            if (lecturer == null) return NotFound();
            lecturer.LecturerCode = model.LecturerCode;
            lecturer.FullName = model.FullName;
            lecturer.Email = model.Email;
            lecturer.Department = model.Department;
            lecturer.DepartmentId = model.DepartmentId;
            lecturer.PhoneNumber = model.PhoneNumber;
            await _context.SaveChangesAsync();
            await SaveCourseAssignmentsAsync(id, model.CourseIds);
            TempData["StatusMessage"] = "Lecturer updated successfully.";
        }
        catch (DbUpdateConcurrencyException)
        {
            if (!await _context.Lecturers.AnyAsync(item => item.Id == id)) return NotFound();
            throw;
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet] public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var lecturer = await _context.Lecturers.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id);
        return lecturer == null ? NotFound() : View(lecturer);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var lecturer = await _context.Lecturers.FindAsync(id);
        if (lecturer != null) { _context.Lecturers.Remove(lecturer); await _context.SaveChangesAsync(); }
        TempData["StatusMessage"] = "Lecturer deleted successfully.";
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadFormOptionsAsync(LecturerFormViewModel model)
    {
        model.Courses = await _context.Courses.OrderBy(course => course.CourseCode).ToListAsync();
        model.Departments = await _context.Departments.OrderBy(department => department.Name).ToListAsync();
    }

    private async Task<LecturerFormViewModel> CreateFormModelAsync()
    {
        var model = new LecturerFormViewModel();
        await LoadFormOptionsAsync(model);
        return model;
    }

    private async Task ValidateSelectionsAsync(LecturerFormViewModel model)
    {
        if (model.DepartmentId.HasValue && !await _context.Departments.AnyAsync(department => department.Id == model.DepartmentId.Value))
            ModelState.AddModelError(nameof(model.DepartmentId), "The selected department is invalid.");
        var selectedCourseIds = model.CourseIds.Distinct().ToList();
        var validCourseCount = await _context.Courses.CountAsync(course => selectedCourseIds.Contains(course.Id));
        if (validCourseCount != selectedCourseIds.Count)
            ModelState.AddModelError(nameof(model.CourseIds), "One or more selected courses are invalid.");
    }

    private async Task SaveCourseAssignmentsAsync(int lecturerId, IEnumerable<int> courseIds)
    {
        var existing = await _context.LecturerCourses.Where(item => item.LecturerId == lecturerId).ToListAsync();
        _context.LecturerCourses.RemoveRange(existing);
        var selectedIds = courseIds.Distinct().ToList();
        var validCourseIds = await _context.Courses.Where(course => selectedIds.Contains(course.Id)).Select(course => course.Id).ToListAsync();
        _context.LecturerCourses.AddRange(validCourseIds.Select(courseId => new LecturerCourse { LecturerId = lecturerId, CourseId = courseId }));
        await _context.SaveChangesAsync();
    }

    private static Lecturer ToLecturer(LecturerFormViewModel model) => new() { LecturerCode = model.LecturerCode, FullName = model.FullName, Email = model.Email, Department = model.Department, DepartmentId = model.DepartmentId, PhoneNumber = model.PhoneNumber };
    private static LecturerFormViewModel ToViewModel(Lecturer lecturer) => new() { Id = lecturer.Id, LecturerCode = lecturer.LecturerCode, FullName = lecturer.FullName, Email = lecturer.Email, Department = lecturer.Department, DepartmentId = lecturer.DepartmentId, PhoneNumber = lecturer.PhoneNumber, CourseIds = lecturer.LecturerCourses.Select(item => item.CourseId).ToList() };
}
