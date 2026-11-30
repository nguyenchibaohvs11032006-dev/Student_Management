using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Student_Management.Data;
using Student_Management.Models;
using Student_Management.ViewModels;

namespace Student_Management.Controllers;

[Authorize(Roles = "Student,Lecturer")]
public class ScheduleController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<IdentityUser> _userManager;
    public ScheduleController(ApplicationDbContext context, UserManager<IdentityUser> userManager) { _context = context; _userManager = userManager; }

    public async Task<IActionResult> MySchedule()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();
        var email = user.Email ?? User.Identity?.Name;
        var schedulesQuery = _context.ClassSchedules.Include(item => item.Classroom).Include(item => item.Course).Include(item => item.Lecturer).AsNoTracking();
        var model = new MyScheduleViewModel();

        if (User.IsInRole("Student"))
        {
            var student = await _context.Students.FirstOrDefaultAsync(item => (item.UserId != null && item.UserId == user.Id) || (item.UserId == null && email != null && item.Email == email));
            if (student != null)
            {
                model.ProfileName = student.FullName; model.ProfileType = "Student";
                var classIds = _context.ClassEnrollments.Where(item => item.StudentId == student.Id).Select(item => item.ClassroomId);
                var schedules = await schedulesQuery.Where(item => classIds.Contains(item.ClassroomId)).ToListAsync();
                var stats = await GetCourseStatsAsync(student.Id, schedules.Select(item => item.CourseId).Distinct());
                model.Items = schedules.Select(item => ToItem(item, stats.GetValueOrDefault(item.CourseId))).OrderBy(item => item.Schedule.StudyDate ?? DateTime.MaxValue).ThenBy(item => item.Schedule.DayOfWeek ?? DayOfWeek.Sunday).ThenBy(item => item.Schedule.StartTime).ToList();
                return View(model);
            }
        }

        if (User.IsInRole("Lecturer"))
        {
            var lecturer = await _context.Lecturers.FirstOrDefaultAsync(item => (item.UserId != null && item.UserId == user.Id) || (item.UserId == null && email != null && item.Email == email));
            if (lecturer != null)
            {
                model.ProfileName = lecturer.FullName; model.ProfileType = "Lecturer";
                model.Items = (await schedulesQuery.Where(item => item.LecturerId == lecturer.Id).ToListAsync()).Select(item => ToItem(item, null)).OrderBy(item => item.Schedule.StudyDate ?? DateTime.MaxValue).ThenBy(item => item.Schedule.DayOfWeek ?? DayOfWeek.Sunday).ThenBy(item => item.Schedule.StartTime).ToList();
                return View(model);
            }
        }

        model.ProfileName = user.Email ?? "User"; model.ProfileType = User.IsInRole("Lecturer") ? "Lecturer" : "Student";
        TempData["ErrorMessage"] = "No matching profile was found.";
        return View(model);
    }

    private async Task<Dictionary<int, CourseAbsenceViewModel>> GetCourseStatsAsync(int studentId, IEnumerable<int> courseIds)
    {
        var courses = await _context.Courses.Where(course => courseIds.Contains(course.Id)).AsNoTracking().ToDictionaryAsync(course => course.Id);
        var records = await _context.AttendanceRecords.Include(record => record.ClassSchedule).Where(record => record.StudentId == studentId && record.Status == "Absent" && record.ClassSchedule != null && courseIds.Contains(record.ClassSchedule.CourseId)).AsNoTracking().ToListAsync();
        return courses.Values.ToDictionary(course => course.Id, course =>
        {
            var absent = records.Where(record => record.ClassSchedule!.CourseId == course.Id).Sum(record => record.Periods);
            return new CourseAbsenceViewModel { CourseId = course.Id, CourseName = course.CourseName, TotalAbsentPeriods = absent, TotalCoursePeriods = course.TotalPeriods, AbsencePercent = course.TotalPeriods > 0 ? Math.Round(absent * 100m / course.TotalPeriods, 2) : 0, MaxAbsencePercent = course.MaxAbsencePercent };
        });
    }

    private static ScheduleItemViewModel ToItem(ClassSchedule schedule, CourseAbsenceViewModel? absence) => new() { Schedule = schedule, Classroom = schedule.Classroom!, CourseAbsence = absence };
}
