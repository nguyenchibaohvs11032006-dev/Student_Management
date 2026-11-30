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
        var classes = await GetAuthorizedClassesQuery().Include(item => item.Course).Include(item => item.Lecturer).Include(item => item.Enrollments).AsNoTracking().ToListAsync();
        var models = new List<AttendanceClassViewModel>();
        foreach (var classroom in classes)
        {
            var count = await _context.AttendanceRecords.CountAsync(record => record.ClassroomId == classroom.Id);
            models.Add(new AttendanceClassViewModel { Classroom = classroom, AttendanceCount = count });
        }
        return View(models);
    }

    [HttpGet]
    public async Task<IActionResult> Session(int classroomId, int? classScheduleId = null, DateTime? attendanceDate = null)
    {
        var classroom = await GetAuthorizedClassesQuery()
            .Include(item => item.Course)
            .Include(item => item.Schedules)
            .Include(item => item.Enrollments).ThenInclude(item => item.Student)
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == classroomId);
        if (classroom == null) return Forbid();
        if (classScheduleId.HasValue && classroom.Schedules.All(schedule => schedule.Id != classScheduleId.Value)) return NotFound();

        var date = (attendanceDate ?? DateTime.Today).Date;
        var records = await _context.AttendanceRecords
            .Where(record => record.ClassroomId == classroomId && record.AttendanceDate == date && record.ClassScheduleId == classScheduleId)
            .AsNoTracking()
            .ToListAsync();
        var recordByStudent = records.ToDictionary(record => record.StudentId);
        var schedule = classroom.Schedules.FirstOrDefault(item => item.Id == classScheduleId);
        var defaultPeriods = schedule?.Periods ?? 1;
        return View(BuildSessionModel(classroom, classScheduleId, date, recordByStudent, defaultPeriods));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Session(AttendanceSessionViewModel model)
    {
        var classroom = await GetAuthorizedClassesQuery()
            .Include(item => item.Course)
            .Include(item => item.Schedules)
            .Include(item => item.Enrollments)
            .FirstOrDefaultAsync(item => item.Id == model.ClassroomId);
        if (classroom == null) return Forbid();
        if (model.ClassScheduleId.HasValue && classroom.Schedules.All(schedule => schedule.Id != model.ClassScheduleId.Value)) return NotFound();

        var date = model.AttendanceDate.Date;
        var schedule = classroom.Schedules.FirstOrDefault(item => item.Id == model.ClassScheduleId);
        foreach (var row in model.Rows)
        {
            if (!classroom.Enrollments.Any(enrollment => enrollment.StudentId == row.StudentId)) continue;
            var record = await _context.AttendanceRecords.FirstOrDefaultAsync(item =>
                item.ClassroomId == model.ClassroomId && item.StudentId == row.StudentId && item.AttendanceDate == date && item.ClassScheduleId == model.ClassScheduleId);
            if (record == null)
            {
                record = new AttendanceRecord { ClassroomId = model.ClassroomId, StudentId = row.StudentId, ClassScheduleId = model.ClassScheduleId, AttendanceDate = date };
                _context.AttendanceRecords.Add(record);
            }
            record.Status = string.Equals(row.Status, "Absent", StringComparison.OrdinalIgnoreCase) ? "Absent" : "Present";
            record.Periods = record.Status == "Absent" ? Math.Max(1, row.Periods > 0 ? row.Periods : schedule?.Periods ?? 1) : 0;
            record.Note = row.Note;
        }

        await RecalculateEnrollmentsAsync(classroom);
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Attendance saved and absence totals recalculated.";
        return RedirectToAction(nameof(Session), new { classroomId = model.ClassroomId, classScheduleId = model.ClassScheduleId, attendanceDate = date.ToString("yyyy-MM-dd") });
    }

    private IQueryable<Classroom> GetAuthorizedClassesQuery()
    {
        var query = _context.Classrooms.AsQueryable();
        if (User.IsInRole("Admin")) return query;
        var userId = _userManager.GetUserId(User);
        var email = User.Identity?.Name;
        return query.Where(classroom => classroom.Lecturer != null &&
            ((classroom.Lecturer.UserId != null && classroom.Lecturer.UserId == userId) ||
             (classroom.Lecturer.UserId == null && email != null && classroom.Lecturer.Email == email)));
    }

    private async Task RecalculateEnrollmentsAsync(Classroom classroom)
    {
        var totalPeriods = classroom.Course?.TotalPeriods ?? 0;
        var maxAbsence = classroom.Course?.MaxAbsencePercent ?? 20;
        var studentIds = classroom.Enrollments.Select(enrollment => enrollment.StudentId).ToList();
        var absentTotals = await _context.AttendanceRecords
            .Where(record => record.ClassroomId == classroom.Id && record.Status == "Absent" && studentIds.Contains(record.StudentId))
            .GroupBy(record => record.StudentId)
            .Select(group => new { StudentId = group.Key, Total = group.Sum(record => record.Periods) })
            .ToDictionaryAsync(item => item.StudentId, item => item.Total);

        foreach (var enrollment in classroom.Enrollments)
        {
            enrollment.TotalAbsentPeriods = absentTotals.GetValueOrDefault(enrollment.StudentId);
            enrollment.AbsencePercent = totalPeriods > 0
                ? Math.Round(enrollment.TotalAbsentPeriods * 100m / totalPeriods, 2)
                : 0;
            enrollment.Status = enrollment.AbsencePercent > maxAbsence ? "Failed" : "Active";
        }
    }

    private static AttendanceSessionViewModel BuildSessionModel(Classroom classroom, int? scheduleId, DateTime date, IReadOnlyDictionary<int, AttendanceRecord> records, int defaultPeriods)
    {
        return new AttendanceSessionViewModel
        {
            ClassroomId = classroom.Id,
            ClassScheduleId = scheduleId,
            ClassCode = classroom.ClassCode,
            CourseName = classroom.Course?.CourseName ?? string.Empty,
            AttendanceDate = date,
            Schedules = classroom.Schedules.OrderBy(schedule => schedule.StudyDate ?? DateTime.MaxValue).ThenBy(schedule => schedule.StartTime).ToList(),
            Rows = classroom.Enrollments.OrderBy(enrollment => enrollment.Student!.StudentCode).Select(enrollment =>
            {
                records.TryGetValue(enrollment.StudentId, out var record);
                return new AttendanceRowViewModel
                {
                    StudentId = enrollment.StudentId,
                    StudentCode = enrollment.Student?.StudentCode ?? string.Empty,
                    StudentName = enrollment.Student?.FullName ?? string.Empty,
                    Status = record?.Status ?? "Present",
                    Periods = record?.Periods > 0 ? record.Periods : defaultPeriods,
                    Note = record?.Note
                };
            }).ToList()
        };
    }
}
