using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Student_Management.Data;
using Student_Management.Models;
using Student_Management.ViewModels;

namespace Student_Management.Controllers;

[Authorize(Roles = "Admin,Lecturer,Student")]
public class GradesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<IdentityUser> _userManager;

    public GradesController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(string? search, GradeResult? result, int? courseId, int? classroomId, int? studentId)
    {
        var query = _context.StudentGrades
            .Include(grade => grade.Student)
            .Include(grade => grade.Course)
            .Include(grade => grade.Classroom)
            .Include(grade => grade.UpdatedByUser)
            .AsNoTracking();

        if (User.IsInRole("Student"))
        {
            var student = await GetCurrentStudentAsync();
            if (student == null) return Forbid();
            query = query.Where(grade => grade.StudentId == student.Id);
        }
        else if (User.IsInRole("Lecturer") && !User.IsInRole("Admin"))
        {
            var lecturer = await GetCurrentLecturerAsync();
            if (lecturer == null) return Forbid();
            query = query.Where(grade => grade.Course!.LecturerId == lecturer.Id
                || grade.Course!.LecturerCourses.Any(item => item.LecturerId == lecturer.Id));
        }
        else if (studentId.HasValue)
        {
            query = query.Where(grade => grade.StudentId == studentId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(grade => grade.Student!.StudentCode.Contains(search)
                || grade.Student.FullName.Contains(search)
                || grade.Course!.CourseCode.Contains(search)
                || grade.Course.CourseName.Contains(search));
        }

        if (result.HasValue) query = query.Where(grade => grade.Result == result.Value);
        if (courseId.HasValue) query = query.Where(grade => grade.CourseId == courseId.Value);
        if (classroomId.HasValue) query = query.Where(grade => grade.ClassroomId == classroomId.Value);

        var grades = await query
            .OrderBy(grade => grade.Student!.FullName)
            .ThenBy(grade => grade.Course!.CourseCode)
            .Select(grade => new StudentGradeListItemViewModel
            {
                Id = grade.Id,
                StudentId = grade.StudentId,
                StudentCode = grade.Student!.StudentCode,
                StudentName = grade.Student.FullName,
                CourseId = grade.CourseId,
                CourseCode = grade.Course!.CourseCode,
                CourseName = grade.Course.CourseName,
                ClassroomId = grade.ClassroomId,
                ClassCode = grade.Classroom!.ClassCode,
                Result = grade.Result,
                Feedback = grade.Feedback,
                IsLocked = grade.IsLocked,
                UpdatedAt = grade.UpdatedAt,
                UpdatedByName = grade.UpdatedByUser!.UserName
            })
            .ToListAsync();

        var entryTargets = User.IsInRole("Student")
            ? new List<StudentGradeEntryTargetViewModel>()
            : await BuildEntryTargetsAsync();

        return View(new StudentGradeIndexViewModel
        {
            Search = search,
            Result = result,
            Grades = grades,
            EntryTargets = entryTargets
        });
    }

    [Authorize(Roles = "Lecturer,Admin")]
    [HttpGet]
    public async Task<IActionResult> Create(int studentId, int courseId, int classroomId)
    {
        var model = await BuildEditModelAsync(new StudentGradeEditViewModel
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
        if (!await IsEnrolledAsync(model.StudentId, model.ClassroomId))
            ModelState.AddModelError(string.Empty, "The student is not enrolled in this class.");
        if (await _context.StudentGrades.AnyAsync(grade => grade.StudentId == model.StudentId
            && grade.CourseId == model.CourseId && grade.ClassroomId == model.ClassroomId))
            ModelState.AddModelError(string.Empty, "A grade already exists for this student, subject, and class.");

        if (!ModelState.IsValid)
        {
            var invalidModel = await BuildEditModelAsync(model);
            return View("Edit", invalidModel ?? model);
        }

        var user = await _userManager.GetUserAsync(User);
        _context.StudentGrades.Add(new StudentGrade
        {
            StudentId = model.StudentId,
            CourseId = model.CourseId,
            ClassroomId = model.ClassroomId,
            Result = model.Result,
            Feedback = Normalize(model.Feedback),
            UpdatedAt = DateTime.UtcNow,
            UpdatedByUserId = user?.Id
        });
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Grade saved successfully.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Lecturer,Admin")]
    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (!id.HasValue) return NotFound();
        var grade = await _context.StudentGrades
            .Include(item => item.Student)
            .Include(item => item.Course)
            .Include(item => item.Classroom)
            .FirstOrDefaultAsync(item => item.Id == id.Value);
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
        var grade = await _context.StudentGrades.FirstOrDefaultAsync(item => item.Id == id);
        if (grade == null) return NotFound();
        if (!await CanManageAsync(grade.CourseId)) return Forbid();
        if (grade.IsLocked && !User.IsInRole("Admin"))
        {
            ModelState.AddModelError(string.Empty, "This grade is locked and can only be changed by an Admin.");
        }

        if (!ModelState.IsValid)
        {
            var invalidModel = await BuildEditModelAsync(model, grade);
            return View(invalidModel ?? model);
        }

        var user = await _userManager.GetUserAsync(User);
        grade.Result = model.Result;
        grade.Feedback = Normalize(model.Feedback);
        grade.UpdatedAt = DateTime.UtcNow;
        grade.UpdatedByUserId = user?.Id;
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Grade updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetLock(int id, bool locked)
    {
        var grade = await _context.StudentGrades.FindAsync(id);
        if (grade == null) return NotFound();
        grade.IsLocked = locked;
        grade.UpdatedAt = DateTime.UtcNow;
        grade.UpdatedByUserId = _userManager.GetUserId(User);
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = locked ? "Grade locked successfully." : "Grade unlocked successfully.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<Student?> GetCurrentStudentAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        var email = user?.Email ?? User.Identity?.Name;
        return await _context.Students.FirstOrDefaultAsync(student =>
            (user != null && student.UserId == user.Id)
            || (student.UserId == null && email != null && student.Email == email));
    }

    private async Task<Lecturer?> GetCurrentLecturerAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        var email = user?.Email ?? User.Identity?.Name;
        return await _context.Lecturers.FirstOrDefaultAsync(lecturer =>
            (user != null && lecturer.UserId == user.Id)
            || (lecturer.UserId == null && email != null && lecturer.Email == email));
    }

    private async Task<bool> CanManageAsync(int courseId)
    {
        if (User.IsInRole("Admin")) return true;
        var lecturer = await GetCurrentLecturerAsync();
        return lecturer != null && await _context.Courses.AnyAsync(course => course.Id == courseId
            && (course.LecturerId == lecturer.Id
                || course.LecturerCourses.Any(item => item.LecturerId == lecturer.Id)));
    }

    private Task<bool> IsEnrolledAsync(int studentId, int classroomId) =>
        _context.ClassEnrollments.AnyAsync(item => item.StudentId == studentId && item.ClassroomId == classroomId);

    private async Task<IList<StudentGradeEntryTargetViewModel>> BuildEntryTargetsAsync()
    {
        var lecturerId = 0;
        if (User.IsInRole("Lecturer") && !User.IsInRole("Admin"))
        {
            var lecturer = await GetCurrentLecturerAsync();
            if (lecturer == null) return new List<StudentGradeEntryTargetViewModel>();
            lecturerId = lecturer.Id;
        }

        var existingKeys = await _context.StudentGrades
            .Select(grade => new { grade.StudentId, grade.CourseId, grade.ClassroomId })
            .ToListAsync();
        var existingKeySet = existingKeys
            .Select(key => $"{key.StudentId}:{key.CourseId}:{key.ClassroomId}")
            .ToHashSet();

        var enrollments = await _context.ClassEnrollments
            .Include(enrollment => enrollment.Student)
            .Include(enrollment => enrollment.Classroom!)
                .ThenInclude(classroom => classroom.Schedules)
                    .ThenInclude(schedule => schedule.Course)
            .AsNoTracking()
            .ToListAsync();

        return enrollments
            .SelectMany(enrollment => enrollment.Classroom?.Schedules
                .Where(schedule => schedule.Course != null
                    && schedule.Status == ClassSchedule.ApprovedStatus
                    && (User.IsInRole("Admin")
                        || schedule.Course!.LecturerId == lecturerId
                        || schedule.Course.LecturerCourses.Any(item => item.LecturerId == lecturerId)))
                .Select(schedule => new StudentGradeEntryTargetViewModel
                {
                    StudentId = enrollment.StudentId,
                    StudentCode = enrollment.Student?.StudentCode ?? string.Empty,
                    StudentName = enrollment.Student?.FullName ?? string.Empty,
                    CourseId = schedule.CourseId,
                    CourseCode = schedule.Course!.CourseCode,
                    CourseName = schedule.Course.CourseName,
                    ClassroomId = enrollment.ClassroomId,
                    ClassCode = enrollment.Classroom.ClassCode
                }) ?? Enumerable.Empty<StudentGradeEntryTargetViewModel>())
            .Where(target => !existingKeySet.Contains($"{target.StudentId}:{target.CourseId}:{target.ClassroomId}"))
            .GroupBy(target => new { target.StudentId, target.CourseId, target.ClassroomId })
            .Select(group => group.First())
            .OrderBy(target => target.StudentName)
            .ThenBy(target => target.CourseCode)
            .ToList();
    }

    private async Task<StudentGradeEditViewModel?> BuildEditModelAsync(StudentGradeEditViewModel model, StudentGrade? grade = null)
    {
        var student = grade?.Student ?? await _context.Students.FindAsync(model.StudentId);
        var course = grade?.Course ?? await _context.Courses.FindAsync(model.CourseId);
        var classroom = grade?.Classroom ?? await _context.Classrooms.FindAsync(model.ClassroomId);
        if (student == null || course == null || classroom == null) return null;
        model.StudentName = student.FullName;
        model.StudentCode = student.StudentCode;
        model.CourseName = course.CourseName;
        model.ClassCode = classroom.ClassCode;
        return model;
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
