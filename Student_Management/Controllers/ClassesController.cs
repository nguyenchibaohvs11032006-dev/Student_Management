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
            .Include(item => item.Enrollments)
            .Include(item => item.Schedules).ThenInclude(schedule => schedule.Course)
            .Include(item => item.Schedules).ThenInclude(schedule => schedule.Lecturer)
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(item => item.ClassCode.Contains(search)
                || item.Schedules.Any(schedule => schedule.Course != null && schedule.Course.CourseName.Contains(search)));
        }

        ViewBag.Search = search;
        return View(await query.OrderBy(item => item.ClassCode).ToListAsync());
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var classroom = await _context.Classrooms
            .Include(item => item.Enrollments).ThenInclude(enrollment => enrollment.Student)
            .Include(item => item.Schedules).ThenInclude(schedule => schedule.Course)
            .Include(item => item.Schedules).ThenInclude(schedule => schedule.Lecturer)
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id);

        if (classroom == null) return NotFound();

        var enrolledIds = classroom.Enrollments.Select(item => item.StudentId).ToHashSet();
        var availableStudents = await _context.Students
            .Where(student => !enrolledIds.Contains(student.Id))
            .OrderBy(student => student.StudentCode)
            .AsNoTracking()
            .ToListAsync();

        var courseMap = classroom.Schedules
            .Where(schedule => schedule.Course != null)
            .Select(schedule => schedule.Course!)
            .GroupBy(course => course.Id)
            .Select(group => group.First())
            .ToList();

        var courseIds = courseMap.Select(course => course.Id).ToList();
        var studentIds = classroom.Enrollments.Select(enrollment => enrollment.StudentId).ToList();

        var absentRecords = await _context.AttendanceRecords
            .Include(record => record.ClassSchedule)
            .Where(record => record.ClassroomId == classroom.Id
                && record.Status == "Absent"
                && studentIds.Contains(record.StudentId)
                && record.ClassSchedule != null
                && courseIds.Contains(record.ClassSchedule.CourseId))
            .AsNoTracking()
            .ToListAsync();

        var attendance = classroom.Enrollments
            .OrderBy(item => item.Student!.StudentCode)
            .Select(enrollment => new ClassStudentAttendanceViewModel
            {
                StudentId = enrollment.StudentId,
                StudentCode = enrollment.Student?.StudentCode ?? string.Empty,
                StudentName = enrollment.Student?.FullName ?? string.Empty,
                Courses = courseMap.Select(course =>
                {
                    var absent = absentRecords
                        .Where(record => record.StudentId == enrollment.StudentId && record.ClassSchedule!.CourseId == course.Id)
                        .Sum(record => record.Periods);
                    var percent = course.TotalPeriods > 0
                        ? Math.Round(absent * 100m / course.TotalPeriods, 2)
                        : 0;

                    return new CourseAbsenceViewModel
                    {
                        CourseId = course.Id,
                        CourseName = course.CourseName,
                        TotalAbsentPeriods = absent,
                        TotalCoursePeriods = course.TotalPeriods,
                        AbsencePercent = percent,
                        MaxAbsencePercent = course.MaxAbsencePercent
                    };
                }).ToList()
            })
            .ToList();

        return View(new ClassDetailsViewModel
        {
            Classroom = classroom,
            AvailableStudents = availableStudents,
            StudentAttendance = attendance
        });
    }

    [HttpGet]
    public IActionResult Create() => View(new Classroom());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Classroom classroom)
    {
        if (await _context.Classrooms.AnyAsync(item => item.ClassCode == classroom.ClassCode))
            ModelState.AddModelError(nameof(classroom.ClassCode), "Class code already exists.");

        if (!ModelState.IsValid) return View(classroom);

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
        return classroom == null ? NotFound() : View(classroom);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Classroom classroom)
    {
        if (id != classroom.Id) return NotFound();

        if (await _context.Classrooms.AnyAsync(item => item.ClassCode == classroom.ClassCode && item.Id != id))
            ModelState.AddModelError(nameof(classroom.ClassCode), "Class code already exists.");

        if (!ModelState.IsValid) return View(classroom);

        _context.Entry(classroom).Property(item => item.ClassCode).IsModified = true;
        _context.Entry(classroom).Property(item => item.MaxStudents).IsModified = true;
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Class updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var classroom = await _context.Classrooms.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id);
        return classroom == null ? NotFound() : View(classroom);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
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

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EnrollStudents(EnrollStudentsViewModel model)
    {
        var classroom = await _context.Classrooms
            .Include(item => item.Enrollments)
            .FirstOrDefaultAsync(item => item.Id == model.ClassroomId);
        if (classroom == null) return NotFound();

        var selected = model.StudentIds.Distinct().ToList();
        var existing = classroom.Enrollments.Select(item => item.StudentId).ToHashSet();
        var newIds = selected.Where(id => !existing.Contains(id)).ToList();

        if (newIds.Count == 0)
        {
            TempData["ErrorMessage"] = "Select at least one new student.";
            return RedirectToAction(nameof(Details), new { id = model.ClassroomId });
        }

        if (existing.Count + newIds.Count > classroom.MaxStudents)
        {
            TempData["ErrorMessage"] = $"The class capacity is {classroom.MaxStudents} students.";
            return RedirectToAction(nameof(Details), new { id = model.ClassroomId });
        }

        var validIds = await _context.Students
            .Where(student => newIds.Contains(student.Id))
            .Select(student => student.Id)
            .ToListAsync();

        _context.ClassEnrollments.AddRange(validIds.Select(studentId => new ClassEnrollment
        {
            ClassroomId = classroom.Id,
            StudentId = studentId
        }));

        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = $"Added {validIds.Count} student(s).";
        return RedirectToAction(nameof(Details), new { id = model.ClassroomId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveStudent(int id, int studentId)
    {
        var enrollment = await _context.ClassEnrollments
            .FirstOrDefaultAsync(item => item.ClassroomId == id && item.StudentId == studentId);
        if (enrollment != null)
        {
            _context.ClassEnrollments.Remove(enrollment);
            await _context.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> AddSchedule(int classroomId)
    {
        if (!await _context.Classrooms.AnyAsync(item => item.Id == classroomId)) return NotFound();
        await LoadScheduleOptionsAsync();
        return View(new ClassScheduleViewModel
        {
            ClassroomId = classroomId,
            Periods = 1,
            StartTime = new TimeSpan(7, 0, 0),
            EndTime = new TimeSpan(9, 0, 0)
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddSchedule(ClassScheduleViewModel model)
    {
        ValidateSchedule(model);
        if (!ModelState.IsValid)
        {
            await LoadScheduleOptionsAsync(model.CourseId, model.LecturerId);
            return View(model);
        }

        if (!await _context.Classrooms.AnyAsync(item => item.Id == model.ClassroomId)) return NotFound();

        _context.ClassSchedules.Add(ToSchedule(model));
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Schedule added successfully.";
        return RedirectToAction(nameof(Details), new { id = model.ClassroomId });
    }

    [HttpGet]
    public async Task<IActionResult> AddWeeklySchedule(int classroomId)
    {
        if (!await _context.Classrooms.AnyAsync(item => item.Id == classroomId)) return NotFound();
        await LoadScheduleOptionsAsync();
        return View(new WeeklyScheduleViewModel
        {
            ClassroomId = classroomId,
            Periods = 1,
            StartTime = new TimeSpan(7, 0, 0),
            EndTime = new TimeSpan(9, 0, 0)
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddWeeklySchedule(WeeklyScheduleViewModel model)
    {
        ValidateWeeklySchedule(model);
        if (!ModelState.IsValid)
        {
            await LoadScheduleOptionsAsync(model.CourseId, model.LecturerId);
            return View(model);
        }

        if (!await _context.Classrooms.AnyAsync(item => item.Id == model.ClassroomId)) return NotFound();

        _context.ClassSchedules.AddRange(model.DaysOfWeek.Distinct().Select(day => ToSchedule(model, day)));
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Weekly schedules added successfully.";
        return RedirectToAction(nameof(Details), new { id = model.ClassroomId });
    }

    [HttpGet]
    public async Task<IActionResult> EditSchedule(int id)
    {
        var schedule = await _context.ClassSchedules.FindAsync(id);
        if (schedule == null) return NotFound();
        await LoadScheduleOptionsAsync(schedule.CourseId, schedule.LecturerId);
        return View(ToViewModel(schedule));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditSchedule(ClassScheduleViewModel model)
    {
        ValidateSchedule(model);
        if (!ModelState.IsValid)
        {
            await LoadScheduleOptionsAsync(model.CourseId, model.LecturerId);
            return View(model);
        }

        var schedule = await _context.ClassSchedules.FindAsync(model.Id);
        if (schedule == null) return NotFound();

        schedule.CourseId = model.CourseId;
        schedule.LecturerId = model.LecturerId;
        schedule.DayOfWeek = model.DayOfWeek;
        schedule.StudyDate = model.StudyDate;
        schedule.StartTime = model.StartTime;
        schedule.EndTime = model.EndTime;
        schedule.Periods = model.Periods;
        schedule.Room = model.Room;
        schedule.Note = model.Note;

        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Schedule updated successfully.";
        return RedirectToAction(nameof(Details), new { id = model.ClassroomId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSchedule(int id, int classroomId)
    {
        var schedule = await _context.ClassSchedules.FindAsync(id);
        if (schedule != null)
        {
            _context.ClassSchedules.Remove(schedule);
            await _context.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Details), new { id = classroomId });
    }

    private async Task LoadScheduleOptionsAsync(int? courseId = null, int? lecturerId = null)
    {
        ViewBag.CourseId = new SelectList(
            await _context.Courses.OrderBy(item => item.CourseCode).ToListAsync(),
            "Id",
            "CourseName",
            courseId);

        IQueryable<Lecturer> lecturers = _context.Lecturers;
        if (courseId.HasValue && courseId.Value > 0)
        {
            lecturers = lecturers.Where(item =>
                item.LecturerCourses.Any(assignment => assignment.CourseId == courseId.Value)
                || item.Courses.Any(course => course.Id == courseId.Value)
                || item.Id == lecturerId);
        }

        ViewBag.LecturerId = new SelectList(
            await lecturers.OrderBy(item => item.FullName).ToListAsync(),
            "Id",
            "FullName",
            lecturerId);
    }

    private void ValidateSchedule(ClassScheduleViewModel model)
    {
        if (model.CourseId <= 0)
            ModelState.AddModelError(nameof(model.CourseId), "Select a course.");
        if (model.DayOfWeek == null && model.StudyDate == null)
            ModelState.AddModelError(string.Empty, "Specify a day or date.");
        if (model.EndTime <= model.StartTime)
            ModelState.AddModelError(nameof(model.EndTime), "End time must be after start time.");
    }

    private void ValidateWeeklySchedule(WeeklyScheduleViewModel model)
    {
        if (model.CourseId <= 0)
            ModelState.AddModelError(nameof(model.CourseId), "Select a course.");
        if (model.DaysOfWeek == null || model.DaysOfWeek.Count == 0)
            ModelState.AddModelError(nameof(model.DaysOfWeek), "Select at least one day.");
        if (model.EndTime <= model.StartTime)
            ModelState.AddModelError(nameof(model.EndTime), "End time must be after start time.");
    }

    private static ClassSchedule ToSchedule(ClassScheduleViewModel model, DayOfWeek? day = null) => new()
    {
        ClassroomId = model.ClassroomId,
        CourseId = model.CourseId,
        LecturerId = model.LecturerId,
        DayOfWeek = day ?? model.DayOfWeek,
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
        CourseId = schedule.CourseId,
        LecturerId = schedule.LecturerId,
        DayOfWeek = schedule.DayOfWeek,
        StudyDate = schedule.StudyDate,
        StartTime = schedule.StartTime,
        EndTime = schedule.EndTime,
        Periods = schedule.Periods,
        Room = schedule.Room,
        Note = schedule.Note
    };
}