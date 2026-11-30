using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Student_Management.Data;
using Student_Management.Models;
using Student_Management.ViewModels;

namespace Student_Management.Controllers;

[Authorize(Roles = "Admin,Lecturer")]
public class AttendanceController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<IdentityUser> _userManager;

    public AttendanceController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var classes = await (await GetAuthorizedClassesQueryAsync())
            .Include(item => item.Enrollments)
            .Include(item => item.Schedules).ThenInclude(schedule => schedule.Course)
            .Include(item => item.Schedules).ThenInclude(schedule => schedule.Lecturer)
            .AsNoTracking()
            .ToListAsync();

        var models = classes.Select(classroom => new AttendanceClassViewModel
        {
            Classroom = classroom,
            AttendanceCount = _context.AttendanceRecords.Count(record => record.ClassroomId == classroom.Id)
        }).ToList();

        return View(models);
    }

    [HttpGet]
    public async Task<IActionResult> Session(int classroomId, int? classScheduleId = null, DateTime? attendanceDate = null)
    {
        var classroom = await LoadAuthorizedClassroomAsync(classroomId);
        if (classroom == null) return Forbid();

        var orderedSchedules = classroom.Schedules
            .Where(item => item.Course != null)
            .OrderBy(item => item.StudyDate ?? DateTime.MaxValue)
            .ThenBy(item => item.StartTime)
            .ToList();

        var schedule = classScheduleId.HasValue
            ? orderedSchedules.FirstOrDefault(item => item.Id == classScheduleId.Value)
            : orderedSchedules.FirstOrDefault();

        if (schedule?.Course == null)
        {
            TempData["ErrorMessage"] = "This class has no schedule with a course yet. Please add a schedule first.";
            return RedirectToAction(nameof(Index));
        }

        if (schedule.Status != ClassSchedule.ApprovedStatus)
        {
            TempData["ErrorMessage"] = $"This schedule is {schedule.Status} and cannot be used for attendance until it is approved.";
            return RedirectToAction(nameof(Index));
        }

        var date = (attendanceDate ?? DateTime.Today).Date;
        var records = await _context.AttendanceRecords
            .Where(record => record.ClassroomId == classroomId
                && record.ClassScheduleId == schedule.Id
                && record.AttendanceDate == date)
            .AsNoTracking()
            .ToListAsync();

        return View(await BuildSessionModelAsync(classroom, schedule, date, records));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Session(AttendanceSessionViewModel model)
    {
        var classroom = await LoadAuthorizedClassroomAsync(model.ClassroomId);
        if (classroom == null) return Forbid();

        var schedule = model.ClassScheduleId.HasValue
            ? classroom.Schedules.FirstOrDefault(item => item.Id == model.ClassScheduleId.Value)
            : classroom.Schedules.FirstOrDefault(item => item.Course != null);

        if (schedule?.Course == null)
        {
            ModelState.AddModelError(nameof(model.ClassScheduleId), "Select a valid schedule.");
            TempData["ErrorMessage"] = "Select a schedule before saving attendance.";
            return RedirectToAction(nameof(Index));
        }

        if (schedule.Status != ClassSchedule.ApprovedStatus)
        {
            TempData["ErrorMessage"] = $"This schedule is {schedule.Status} and cannot be used for attendance until it is approved.";
            return RedirectToAction(nameof(Index));
        }

        if (!ModelState.IsValid)
        {
            return View(await BuildSessionModelAsync(classroom, schedule, model.AttendanceDate.Date, new List<AttendanceRecord>(), model.Rows));
        }

        var date = model.AttendanceDate.Date;
        foreach (var row in model.Rows)
        {
            if (!classroom.Enrollments.Any(enrollment => enrollment.StudentId == row.StudentId)) continue;

            var record = await _context.AttendanceRecords.FirstOrDefaultAsync(item =>
                item.ClassroomId == model.ClassroomId
                && item.ClassScheduleId == schedule.Id
                && item.StudentId == row.StudentId
                && item.AttendanceDate == date);

            if (record == null)
            {
                record = new AttendanceRecord
                {
                    ClassroomId = model.ClassroomId,
                    ClassScheduleId = schedule.Id,
                    StudentId = row.StudentId,
                    AttendanceDate = date
                };
                _context.AttendanceRecords.Add(record);
            }

            record.Status = row.Status == "Absent" ? "Absent" : "Present";
            record.Periods = record.Status == "Absent" ? Math.Max(1, row.Periods) : 0;
            record.Note = row.Note;
        }

        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Attendance saved.";
        return RedirectToAction(nameof(Session), new
        {
            classroomId = model.ClassroomId,
            classScheduleId = schedule.Id,
            attendanceDate = date.ToString("yyyy-MM-dd")
        });
    }

    private async Task<IQueryable<Classroom>> GetAuthorizedClassesQueryAsync()
    {
        if (User.IsInRole("Admin")) return _context.Classrooms;
        var user = await _userManager.GetUserAsync(User);
        var email = user?.Email ?? User.Identity?.Name;
        var lecturer = await _context.Lecturers.FirstOrDefaultAsync(item =>
            (user != null && item.UserId == user.Id) ||
            (item.UserId == null && email != null && item.Email == email));

        return lecturer == null
            ? _context.Classrooms.Where(_ => false)
            : _context.Classrooms.Where(classroom => classroom.Schedules.Any(schedule => schedule.LecturerId == lecturer.Id));
    }

    private async Task<Classroom?> LoadAuthorizedClassroomAsync(int classroomId)
    {
        return await (await GetAuthorizedClassesQueryAsync())
            .Include(item => item.Enrollments).ThenInclude(item => item.Student)
            .Include(item => item.Schedules).ThenInclude(item => item.Course)
            .Include(item => item.Schedules).ThenInclude(item => item.Lecturer)
            .FirstOrDefaultAsync(item => item.Id == classroomId);
    }

    private async Task<AttendanceSessionViewModel> BuildSessionModelAsync(
        Classroom classroom,
        ClassSchedule schedule,
        DateTime date,
        IList<AttendanceRecord> records,
        IList<AttendanceRowViewModel>? postedRows = null)
    {
        var absentTotals = await _context.AttendanceRecords
            .Include(record => record.ClassSchedule)
            .Where(record => record.ClassroomId == classroom.Id
                && record.StudentId != 0
                && record.Status == "Absent"
                && record.ClassSchedule != null
                && record.ClassSchedule.CourseId == schedule.CourseId)
            .GroupBy(record => record.StudentId)
            .Select(group => new { StudentId = group.Key, Total = group.Sum(record => record.Periods) })
            .ToDictionaryAsync(item => item.StudentId, item => item.Total);

        var course = schedule.Course!;
        var rows = classroom.Enrollments
            .OrderBy(item => item.Student!.StudentCode)
            .Select(enrollment =>
            {
                var existing = records.FirstOrDefault(record => record.StudentId == enrollment.StudentId);
                var posted = postedRows?.FirstOrDefault(row => row.StudentId == enrollment.StudentId);
                var absent = absentTotals.GetValueOrDefault(enrollment.StudentId);

                return new AttendanceRowViewModel
                {
                    StudentId = enrollment.StudentId,
                    StudentCode = enrollment.Student?.StudentCode ?? string.Empty,
                    StudentName = enrollment.Student?.FullName ?? string.Empty,
                    Status = posted?.Status ?? existing?.Status ?? "Present",
                    Periods = posted?.Periods ?? existing?.Periods ?? schedule.Periods,
                    Note = posted?.Note ?? existing?.Note,
                    TotalAbsentPeriods = absent,
                    AbsencePercent = course.TotalPeriods > 0
                        ? Math.Round(absent * 100m / course.TotalPeriods, 2)
                        : 0,
                    MaxAbsencePercent = course.MaxAbsencePercent
                };
            })
            .ToList();

        return new AttendanceSessionViewModel
        {
            ClassroomId = classroom.Id,
            ClassScheduleId = schedule.Id,
            ClassCode = classroom.ClassCode,
            CourseName = course.CourseName,
            TotalCoursePeriods = course.TotalPeriods,
            MaxAbsencePercent = course.MaxAbsencePercent,
            AttendanceDate = date,
            Schedules = classroom.Schedules
                .OrderBy(item => item.StudyDate ?? DateTime.MaxValue)
                .ThenBy(item => item.StartTime)
                .ToList(),
            Rows = rows
        };
    }
}