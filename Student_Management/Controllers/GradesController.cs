using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Student_Management.Models;
using Student_Management.Services;
using Student_Management.ViewModels;

namespace Student_Management.Controllers;

[Authorize(Roles = "Admin,Lecturer,Student")]
public class GradesController : Controller
{
    private readonly IGradeService _gradeService;
    private readonly UserManager<IdentityUser> _userManager;

    public GradesController(IGradeService gradeService, UserManager<IdentityUser> userManager)
    {
        _gradeService = gradeService;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(string? search, GradeResult? result, int? courseId, int? classroomId, int? studentId)
    {
        var currentStudent = User.IsInRole("Student") ? await GetCurrentStudentAsync() : null;
        if (User.IsInRole("Student") && currentStudent == null) return Forbid();

        var currentLecturer = User.IsInRole("Lecturer") && !User.IsInRole("Admin")
            ? await GetCurrentLecturerAsync()
            : null;
        if (User.IsInRole("Lecturer") && !User.IsInRole("Admin") && currentLecturer == null) return Forbid();

        var model = await _gradeService.GetIndexAsync(
            search,
            result,
            courseId,
            classroomId,
            studentId,
            currentStudent?.Id,
            currentLecturer?.Id,
            User.IsInRole("Admin"));

        return View(model);
    }

    [Authorize(Roles = "Lecturer,Admin")]
    [HttpGet]
    public async Task<IActionResult> Create(int studentId, int courseId, int classroomId)
    {
        var model = await _gradeService.BuildEditModelAsync(new StudentGradeEditViewModel
        {
            StudentId = studentId,
            CourseId = courseId,
            ClassroomId = classroomId
        });
        if (model == null) return NotFound();
        if (!await CanManageAsync(model.CourseId)) return Forbid();
        return View("Edit", model);
    }

    [Authorize(Roles = "Lecturer,Admin")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(StudentGradeEditViewModel model)
    {
        if (!await CanManageAsync(model.CourseId)) return Forbid();
        if (!await _gradeService.IsEnrolledAsync(model.StudentId, model.ClassroomId))
            ModelState.AddModelError(string.Empty, "The student is not enrolled in this class.");
        if (await _gradeService.ExistsAsync(model.StudentId, model.CourseId, model.ClassroomId))
            ModelState.AddModelError(string.Empty, "A grade already exists for this student, subject, and class.");

        if (!ModelState.IsValid)
        {
            var invalidModel = await _gradeService.BuildEditModelAsync(model);
            return View("Edit", invalidModel ?? model);
        }

        try
        {
            await _gradeService.CreateAsync(model, _userManager.GetUserId(User));
        }
        catch (InvalidOperationException exception)
        {
            ModelState.AddModelError(string.Empty, exception.Message);
            var invalidModel = await _gradeService.BuildEditModelAsync(model);
            return View("Edit", invalidModel ?? model);
        }

        TempData["StatusMessage"] = "Grade saved successfully.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Lecturer,Admin")]
    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (!id.HasValue) return NotFound();
        var grade = await _gradeService.GetByIdAsync(id.Value);
        if (grade == null) return NotFound();
        if (!await CanManageAsync(grade.CourseId)) return Forbid();

        return View(new StudentGradeEditViewModel
        {
            Id = grade.Id,
            StudentId = grade.StudentId,
            CourseId = grade.CourseId,
            ClassroomId = grade.ClassroomId,
            Result = grade.Result,
            Feedback = grade.Feedback,
            IsLocked = grade.IsLocked,
            StudentName = grade.Student?.FullName ?? string.Empty,
            StudentCode = grade.Student?.StudentCode ?? string.Empty,
            CourseName = grade.Course?.CourseName ?? string.Empty,
            ClassCode = grade.Classroom?.ClassCode ?? string.Empty
        });
    }

    [Authorize(Roles = "Lecturer,Admin")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, StudentGradeEditViewModel model)
    {
        if (id != model.Id) return NotFound();
        var grade = await _gradeService.GetByIdAsync(id);
        if (grade == null) return NotFound();
        if (!await CanManageAsync(grade.CourseId)) return Forbid();
        if (grade.IsLocked && !User.IsInRole("Admin"))
            ModelState.AddModelError(string.Empty, "This grade is locked and can only be changed by an Admin.");

        if (!ModelState.IsValid)
        {
            var invalidModel = await _gradeService.BuildEditModelAsync(model);
            return View(invalidModel ?? model);
        }

        try
        {
            await _gradeService.UpdateAsync(id, model, _userManager.GetUserId(User), User.IsInRole("Admin"));
        }
        catch (InvalidOperationException exception)
        {
            ModelState.AddModelError(string.Empty, exception.Message);
            var invalidModel = await _gradeService.BuildEditModelAsync(model);
            return View(invalidModel ?? model);
        }

        TempData["StatusMessage"] = "Grade updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetLock(int id, bool locked)
    {
        if (!await _gradeService.SetLockAsync(id, locked, _userManager.GetUserId(User))) return NotFound();
        TempData["StatusMessage"] = locked ? "Grade locked successfully." : "Grade unlocked successfully.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<Student?> GetCurrentStudentAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        var email = user?.Email ?? User.Identity?.Name;
        return await _gradeService.GetCurrentStudentAsync(user?.Id, email);
    }

    private async Task<Lecturer?> GetCurrentLecturerAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        var email = user?.Email ?? User.Identity?.Name;
        return await _gradeService.GetCurrentLecturerAsync(user?.Id, email);
    }

    private async Task<bool> CanManageAsync(int courseId)
    {
        if (User.IsInRole("Admin")) return true;
        var lecturer = await GetCurrentLecturerAsync();
        return await _gradeService.CanManageCourseAsync(courseId, lecturer?.Id, false);
    }
}
