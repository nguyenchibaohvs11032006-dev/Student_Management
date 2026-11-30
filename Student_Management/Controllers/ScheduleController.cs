using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Student_Management.Data;
using Student_Management.ViewModels;

namespace Student_Management.Controllers;

[Authorize(Roles = "Student,Lecturer")]
public class ScheduleController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<IdentityUser> _userManager;

    public ScheduleController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<IActionResult> MySchedule()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var email = user.Email ?? User.Identity?.Name;
        var userId = user.Id;
        var model = new MyScheduleViewModel();
        var scheduleQuery = _context.ClassSchedules
            .Include(schedule => schedule.Classroom!).ThenInclude(classroom => classroom.Course)
            .Include(schedule => schedule.Classroom!).ThenInclude(classroom => classroom.Lecturer)
            .AsNoTracking();

        if (User.IsInRole("Student"))
        {
            var student = await _context.Students.FirstOrDefaultAsync(item =>
                (item.UserId != null && item.UserId == userId) || (item.UserId == null && email != null && item.Email == email));
            if (student != null)
            {
                model.ProfileName = student.FullName;
                model.ProfileType = "Student";
                var classroomIds = _context.ClassEnrollments.Where(enrollment => enrollment.StudentId == student.Id).Select(enrollment => enrollment.ClassroomId);
                var schedules = await scheduleQuery.Where(schedule => classroomIds.Contains(schedule.ClassroomId)).ToListAsync();
                var enrollments = await _context.ClassEnrollments.Where(enrollment => enrollment.StudentId == student.Id && classroomIds.Contains(enrollment.ClassroomId)).ToListAsync();
                model.Items = schedules.Select(schedule => ToItem(schedule, enrollments.FirstOrDefault(enrollment => enrollment.ClassroomId == schedule.ClassroomId))).OrderBy(item => item.Schedule.StudyDate ?? DateTime.MaxValue).ThenBy(item => item.Schedule.DayOfWeek ?? DayOfWeek.Sunday).ThenBy(item => item.Schedule.StartTime).ToList();
                return View(model);
            }
        }

        if (User.IsInRole("Lecturer"))
        {
            var lecturer = await _context.Lecturers.FirstOrDefaultAsync(item =>
                (item.UserId != null && item.UserId == userId) || (item.UserId == null && email != null && item.Email == email));
            if (lecturer != null)
            {
                model.ProfileName = lecturer.FullName;
                model.ProfileType = "Lecturer";
                var schedules = await scheduleQuery.Where(schedule => schedule.Classroom!.LecturerId == lecturer.Id).ToListAsync();
                model.Items = schedules.Select(schedule => ToItem(schedule, null)).OrderBy(item => item.Schedule.StudyDate ?? DateTime.MaxValue).ThenBy(item => item.Schedule.DayOfWeek ?? DayOfWeek.Sunday).ThenBy(item => item.Schedule.StartTime).ToList();
                return View(model);
            }
        }

        model.ProfileName = user.Email ?? "User";
        model.ProfileType = User.IsInRole("Lecturer") ? "Lecturer" : "Student";
        TempData["ErrorMessage"] = "No matching student or lecturer profile was found.";
        return View(model);
    }

    private static ScheduleItemViewModel ToItem(Student_Management.Models.ClassSchedule schedule, Student_Management.Models.ClassEnrollment? enrollment) => new()
    {
        Schedule = schedule,
        Classroom = schedule.Classroom!,
        Enrollment = enrollment
    };
}
