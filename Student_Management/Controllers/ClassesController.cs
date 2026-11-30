using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Student_Management.Data;
using Student_Management.Models;
using Student_Management.ViewModels;

namespace Student_Management.Controllers;

[Authorize(Roles = "Admin")]
public class ClassesController : Controller
{
    private readonly ApplicationDbContext _context;

    public ClassesController(ApplicationDbContext context) => _context = context;

    public async Task<IActionResult> Index(string? search)
    {
        IQueryable<Classroom> query = _context.Classrooms
            .Include(classroom => classroom.Course)
            .Include(classroom => classroom.Lecturer)
            .Include(classroom => classroom.Enrollments)
            .Include(classroom => classroom.Schedules)
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(classroom => classroom.ClassCode.Contains(search)
                || (classroom.Course != null && classroom.Course.CourseName.Contains(search))
                || (classroom.Lecturer != null && classroom.Lecturer.FullName.Contains(search)));
        }

        ViewBag.Search = search;
        return View(await query.OrderBy(classroom => classroom.ClassCode).ToListAsync());
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var classroom = await _context.Classrooms
            .Include(item => item.Course)
            .Include(item => item.Lecturer)
            .Include(item => item.Enrollments).ThenInclude(enrollment => enrollment.Student)
            .Include(item => item.Schedules)
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id);
        if (classroom == null) return NotFound();

        var enrolledIds = classroom.Enrollments.Select(enrollment => enrollment.StudentId).ToHashSet();
        var availableStudents = await _context.Students
            .Where(student => !enrolledIds.Contains(student.Id))
            .OrderBy(student => student.StudentCode)
            .AsNoTracking()
            .ToListAsync();

        return View(new ClassDetailsViewModel { Classroom = classroom, AvailableStudents = availableStudents });
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadClassOptionsAsync();
        return View(new Classroom());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Classroom classroom)
    {
        await ValidateClassReferencesAsync(classroom);
        if (!ModelState.IsValid)
        {
            await LoadClassOptionsAsync(classroom.CourseId, classroom.LecturerId);
            return View(classroom);
        }

        _context.Classrooms.Add(classroom);
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Class created successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var classroom = await _context.Classrooms.FindAsync(id);
        if (classroom == null) return NotFound();
        await LoadClassOptionsAsync(classroom.CourseId, classroom.LecturerId);
        return View(classroom);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Classroom classroom)
    {
        if (id != classroom.Id) return NotFound();
        await ValidateClassReferencesAsync(classroom);
        if (!ModelState.IsValid)
        {
            await LoadClassOptionsAsync(classroom.CourseId, classroom.LecturerId);
            return View(classroom);
        }

        try
        {
            _context.Classrooms.Update(classroom);
            await _context.SaveChangesAsync();
            TempData["StatusMessage"] = "Class updated successfully.";
        }
        catch (DbUpdateConcurrencyException)
        {
            if (!await _context.Classrooms.AnyAsync(item => item.Id == id)) return NotFound();
            throw;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var classroom = await _context.Classrooms
            .Include(item => item.Course)
            .Include(item => item.Lecturer)
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id);
        return classroom == null ? NotFound() : View(classroom);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var classroom = await _context.Classrooms.FindAsync(id);
        if (classroom != null)
        {
            _context.Classrooms.Remove(classroom);
            await _context.SaveChangesAsync();
        }

        TempData["StatusMessage"] = "Class deleted successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EnrollStudents(EnrollStudentsViewModel model)
    {
        var classroom = await _context.Classrooms
            .Include(item => item.Enrollments)
            .FirstOrDefaultAsync(item => item.Id == model.ClassroomId);
        if (classroom == null) return NotFound();

        var studentIds = model.StudentIds.Distinct().ToList();
        if (studentIds.Count == 0)
        {
            TempData["ErrorMessage"] = "Select at least one student.";
            return RedirectToAction(nameof(Details), new { id = model.ClassroomId });
        }

        var existingIds = classroom.Enrollments.Select(enrollment => enrollment.StudentId).ToHashSet();
        var newIds = studentIds.Where(studentId => !existingIds.Contains(studentId)).ToList();
        if (existingIds.Count + newIds.Count > classroom.MaxStudents)
        {
            TempData["ErrorMessage"] = $"The class capacity is {classroom.MaxStudents} students.";
            return RedirectToAction(nameof(Details), new { id = model.ClassroomId });
        }

        var validIds = await _context.Students.Where(student => newIds.Contains(student.Id)).Select(student => student.Id).ToListAsync();
        _context.ClassEnrollments.AddRange(validIds.Select(studentId => new ClassEnrollment
        {
            ClassroomId = classroom.Id,
            StudentId = studentId,
            EnrolledDate = DateTime.UtcNow.Date
        }));
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = $"Added {validIds.Count} student(s) to the class.";
        return RedirectToAction(nameof(Details), new { id = model.ClassroomId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveStudent(int id, int studentId)
    {
        var enrollment = await _context.ClassEnrollments.FirstOrDefaultAsync(item => item.ClassroomId == id && item.StudentId == studentId);
        if (enrollment != null)
        {
            _context.ClassEnrollments.Remove(enrollment);
            await _context.SaveChangesAsync();
            TempData["StatusMessage"] = "Student removed from the class.";
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> AddSchedule(int classroomId)
    {
        var classroom = await _context.Classrooms.AsNoTracking().FirstOrDefaultAsync(item => item.Id == classroomId);
        if (classroom == null) return NotFound();
        return View(new ClassScheduleViewModel { ClassroomId = classroomId, Periods = 1, StartTime = new TimeSpan(7, 0, 0), EndTime = new TimeSpan(9, 0, 0) });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddSchedule(ClassScheduleViewModel model)
    {
        var classroom = await _context.Classrooms.AsNoTracking().FirstOrDefaultAsync(item => item.Id == model.ClassroomId);
        if (classroom == null) return NotFound();
        ValidateSchedule(model);
        if (!ModelState.IsValid) return View(model);

        _context.ClassSchedules.Add(ToSchedule(model));
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Schedule added successfully.";
        return RedirectToAction(nameof(Details), new { id = model.ClassroomId });
    }

    [HttpGet]
    public async Task<IActionResult> EditSchedule(int id)
    {
        var schedule = await _context.ClassSchedules.FindAsync(id);
        if (schedule == null) return NotFound();
        return View(ToViewModel(schedule));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditSchedule(ClassScheduleViewModel model)
    {
        var schedule = await _context.ClassSchedules.FindAsync(model.Id);
        if (schedule == null) return NotFound();
        ValidateSchedule(model);
        if (!ModelState.IsValid) return View(model);

        schedule.DayOfWeek = model.DayOfWeek;
        schedule.StudyDate = model.StudyDate;
        schedule.StartTime = model.StartTime;
        schedule.EndTime = model.EndTime;
        schedule.Room = model.Room;
        schedule.Periods = model.Periods;
        schedule.Note = model.Note;
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Schedule updated successfully.";
        return RedirectToAction(nameof(Details), new { id = model.ClassroomId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSchedule(int id, int classroomId)
    {
        var schedule = await _context.ClassSchedules.FindAsync(id);
        if (schedule != null)
        {
            _context.ClassSchedules.Remove(schedule);
            await _context.SaveChangesAsync();
            TempData["StatusMessage"] = "Schedule deleted successfully.";
        }
        return RedirectToAction(nameof(Details), new { id = classroomId });
    }

    private async Task LoadClassOptionsAsync(int? courseId = null, int? lecturerId = null)
    {
        ViewBag.CourseId = new SelectList(await _context.Courses.OrderBy(course => course.CourseCode).ToListAsync(), "Id", "CourseName", courseId);
        IQueryable<Lecturer> lecturers = _context.Lecturers;
        if (courseId.HasValue && courseId.Value > 0)
        {
            lecturers = lecturers.Where(lecturer => lecturer.LecturerCourses.Any(assignment => assignment.CourseId == courseId.Value)
                || lecturer.Courses.Any(course => course.Id == courseId.Value)
                || lecturer.Id == lecturerId);
        }
        ViewBag.LecturerId = new SelectList(await lecturers.OrderBy(lecturer => lecturer.FullName).ToListAsync(), "Id", "FullName", lecturerId);
    }

    private async Task ValidateClassReferencesAsync(Classroom classroom)
    {
        if (!await _context.Courses.AnyAsync(course => course.Id == classroom.CourseId)) ModelState.AddModelError(nameof(classroom.CourseId), "Select a valid course.");
        if (!await _context.Lecturers.AnyAsync(lecturer => lecturer.Id == classroom.LecturerId)) ModelState.AddModelError(nameof(classroom.LecturerId), "Select a valid lecturer.");
    }

    private void ValidateSchedule(ClassScheduleViewModel model)
    {
        if (model.DayOfWeek == null && model.StudyDate == null) ModelState.AddModelError(string.Empty, "Specify a day of week or a study date.");
        if (model.EndTime <= model.StartTime) ModelState.AddModelError(nameof(model.EndTime), "End time must be after start time.");
    }

    private static ClassSchedule ToSchedule(ClassScheduleViewModel model) => new()
    {
        ClassroomId = model.ClassroomId,
        DayOfWeek = model.DayOfWeek,
        StudyDate = model.StudyDate,
        StartTime = model.StartTime,
        EndTime = model.EndTime,
        Periods = model.Periods,
        Room = model.Room,
        Note = model.Note
    };

    private static ClassScheduleViewModel ToViewModel(ClassSchedule schedule) => new()
    {
        Id = schedule.Id,
        ClassroomId = schedule.ClassroomId,
        DayOfWeek = schedule.DayOfWeek,
        StudyDate = schedule.StudyDate,
        StartTime = schedule.StartTime,
        EndTime = schedule.EndTime,
        Periods = schedule.Periods,
        Room = schedule.Room,
        Note = schedule.Note
    };
}
