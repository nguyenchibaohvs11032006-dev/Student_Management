using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Student_Management.Data;
using Student_Management.Models;
using Student_Management.ViewModels;

namespace Student_Management.Controllers;

[Authorize(Roles = "Admin,Lecturer,Student")]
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

        var email = (user.Email ?? User.Identity?.Name ?? string.Empty).Trim();
        var schedulesQuery = _context.ClassSchedules
            .Include(item => item.Classroom)
            .Include(item => item.Course)
            .Include(item => item.Lecturer)
            .AsNoTracking();

        var model = new MyScheduleViewModel();

        if (User.IsInRole("Student"))
        {
            var student = await _context.Students.FirstOrDefaultAsync(item =>
                item.UserId == user.Id ||
                (!string.IsNullOrEmpty(email) && item.Email.ToLower() == email.ToLower()));

            if (student == null)
            {
                var claims = await _userManager.GetClaimsAsync(user);
                var displayName = claims.FirstOrDefault(c => c.Type == "DisplayName")?.Value
                    ?? (!string.IsNullOrEmpty(email) ? email.Split('@')[0] : "Student");

                student = new Student
                {
                    UserId = user.Id,
                    FullName = displayName,
                    Email = email,
                    StudentCode = $"SV{DateTime.Now:yyMMddHHmmss}"
                };

                _context.Students.Add(student);
                await _context.SaveChangesAsync();
            }
            else if (string.IsNullOrWhiteSpace(student.UserId))
            {
                student.UserId = user.Id;
                await _context.SaveChangesAsync();
            }

            model.ProfileName = student.FullName;
            model.ProfileType = "Student";

            var classIds = _context.ClassEnrollments
                .Where(item => item.StudentId == student.Id)
                .Select(item => item.ClassroomId);

            var schedules = await schedulesQuery
                .Where(item => classIds.Contains(item.ClassroomId))
                .ToListAsync();

            var stats = await GetCourseStatsAsync(student.Id, schedules.Select(item => item.CourseId).Distinct());

            model.Items = schedules
                .Select(item => ToItem(item, stats.GetValueOrDefault(item.CourseId)))
                .OrderBy(item => item.Schedule.StudyDate ?? DateTime.MaxValue)
                .ThenBy(item => item.Schedule.DayOfWeek ?? DayOfWeek.Sunday)
                .ThenBy(item => item.Schedule.StartTime)
                .ToList();

            return View(model);
        }

        if (User.IsInRole("Lecturer"))
        {
            var lecturer = await _context.Lecturers.FirstOrDefaultAsync(item =>
                item.UserId == user.Id ||
                (!string.IsNullOrEmpty(email) && item.Email.ToLower() == email.ToLower()));

            if (lecturer == null)
            {
                var claims = await _userManager.GetClaimsAsync(user);
                var displayName = claims.FirstOrDefault(c => c.Type == "DisplayName")?.Value
                    ?? (!string.IsNullOrEmpty(email) ? email.Split('@')[0] : "Lecturer");

                lecturer = new Lecturer
                {
                    UserId = user.Id,
                    FullName = displayName,
                    Email = email,
                    LecturerCode = $"GV{DateTime.Now:yyMMddHHmmss}"
                };

                _context.Lecturers.Add(lecturer);
                await _context.SaveChangesAsync();
            }
            else if (string.IsNullOrWhiteSpace(lecturer.UserId))
            {
                lecturer.UserId = user.Id;
                await _context.SaveChangesAsync();
            }

            model.ProfileName = lecturer.FullName;
            model.ProfileType = "Lecturer";
            model.Items = (await schedulesQuery.Where(item => item.LecturerId == lecturer.Id).ToListAsync())
                .Select(item => ToItem(item, null))
                .OrderBy(item => item.Schedule.StudyDate ?? DateTime.MaxValue)
                .ThenBy(item => item.Schedule.DayOfWeek ?? DayOfWeek.Sunday)
                .ThenBy(item => item.Schedule.StartTime)
                .ToList();

            return View(model);
        }

        model.ProfileName = !string.IsNullOrEmpty(email) ? email : "User";
        model.ProfileType = User.IsInRole("Lecturer") ? "Lecturer" : "Student";
        TempData["ErrorMessage"] = "No matching profile was found.";
        return View(model);
    }

    [Authorize(Roles = "Student")]
    [HttpGet]
    public async Task<IActionResult> Register(string? search)
    {
        var student = await GetOrCreateStudentAsync();
        if (student == null) return Challenge();

        var normalizedSearch = search?.Trim();
        var classesQuery = _context.Classrooms
            .Include(classroom => classroom.Enrollments)
            .Include(classroom => classroom.Schedules.Where(schedule => schedule.Status == ClassSchedule.ApprovedStatus))
                .ThenInclude(schedule => schedule.Course)
            .Include(classroom => classroom.Schedules.Where(schedule => schedule.Status == ClassSchedule.ApprovedStatus))
                .ThenInclude(schedule => schedule.Lecturer)
            .AsNoTracking()
            .Where(classroom => classroom.Schedules.Any(schedule => schedule.Status == ClassSchedule.ApprovedStatus));

        if (!string.IsNullOrWhiteSpace(normalizedSearch))
        {
            var searchValue = normalizedSearch.ToLower();
            classesQuery = classesQuery.Where(classroom =>
                classroom.ClassCode.ToLower().Contains(searchValue) ||
                classroom.Schedules.Any(schedule => schedule.Status == ClassSchedule.ApprovedStatus
                    && schedule.Course != null
                    && schedule.Course.CourseName.ToLower().Contains(searchValue)));
        }

        var enrolledClassroomIds = await _context.ClassEnrollments
            .Where(enrollment => enrollment.StudentId == student.Id)
            .Select(enrollment => enrollment.ClassroomId)
            .ToListAsync();
        var enrolledClassroomIdSet = enrolledClassroomIds.ToHashSet();

        var requests = await _context.ScheduleRegistrationRequests
            .Include(request => request.Classroom)
            .Where(request => request.StudentId == student.Id)
            .OrderByDescending(request => request.CreatedAt)
            .AsNoTracking()
            .ToListAsync();

        var activeRequests = requests
            .Where(request => request.Status == ScheduleRegistrationRequest.PendingStatus
                || request.Status == ScheduleRegistrationRequest.ApprovedStatus)
            .GroupBy(request => request.ClassroomId)
            .ToDictionary(group => group.Key, group => group.First());

        var classes = await classesQuery.OrderBy(classroom => classroom.ClassCode).ToListAsync();
        var model = new ScheduleRegistrationViewModel
        {
            Search = search,
            Requests = requests,
            Classes = classes.Select(classroom => new ClassRegistrationItemViewModel
            {
                Classroom = classroom,
                Schedules = classroom.Schedules.OrderBy(schedule => schedule.StudyDate ?? DateTime.MaxValue)
                    .ThenBy(schedule => schedule.DayOfWeek ?? DayOfWeek.Sunday)
                    .ThenBy(schedule => schedule.StartTime)
                    .ToList(),
                EnrollmentCount = classroom.Enrollments.Count,
                IsEnrolled = enrolledClassroomIdSet.Contains(classroom.Id),
                ActiveRequest = activeRequests.GetValueOrDefault(classroom.Id)
            }).ToList()
        };

        return View(model);
    }

    [Authorize(Roles = "Student")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Enroll(int classroomId)
    {
        var student = await GetOrCreateStudentAsync();
        if (student == null) return Challenge();

        var classroom = await _context.Classrooms
            .Include(item => item.Enrollments)
            .Include(item => item.Schedules.Where(schedule => schedule.Status == ClassSchedule.ApprovedStatus))
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == classroomId);

        if (classroom == null)
        {
            TempData["ErrorMessage"] = "The selected class could not be found.";
            return RedirectToAction(nameof(Register));
        }

        if (classroom.Enrollments.Any(enrollment => enrollment.StudentId == student.Id))
        {
            TempData["ErrorMessage"] = "You are already registered for this class.";
            return RedirectToAction(nameof(Register));
        }

        var existingRequest = await _context.ScheduleRegistrationRequests
            .Where(request => request.StudentId == student.Id
                && request.ClassroomId == classroomId
                && (request.Status == ScheduleRegistrationRequest.PendingStatus
                    || request.Status == ScheduleRegistrationRequest.ApprovedStatus))
            .OrderByDescending(request => request.CreatedAt)
            .FirstOrDefaultAsync();
        if (existingRequest != null)
        {
            TempData["ErrorMessage"] = existingRequest.Status == ScheduleRegistrationRequest.PendingStatus
                ? "A registration request for this class is already pending."
                : "You already have an approved registration for this class.";
            return RedirectToAction(nameof(Register));
        }

        if (classroom.Enrollments.Count >= classroom.MaxStudents)
        {
            TempData["ErrorMessage"] = "This class is full and cannot accept more students.";
            return RedirectToAction(nameof(Register));
        }

        var enrolledClassroomIds = await _context.ClassEnrollments
            .Where(enrollment => enrollment.StudentId == student.Id)
            .Select(enrollment => enrollment.ClassroomId)
            .ToListAsync();
        var existingSchedules = await _context.ClassSchedules
            .Where(schedule => enrolledClassroomIds.Contains(schedule.ClassroomId)
                && schedule.Status == ClassSchedule.ApprovedStatus)
            .AsNoTracking()
            .ToListAsync();

        var conflictingSchedule = classroom.Schedules.FirstOrDefault(candidate =>
            existingSchedules.Any(existing => SchedulesOverlap(candidate, existing)));
        if (conflictingSchedule != null)
        {
            TempData["ErrorMessage"] = "Registration was rejected because this class has a schedule conflict with one of your enrolled classes.";
            return RedirectToAction(nameof(Register));
        }

        _context.ScheduleRegistrationRequests.Add(new ScheduleRegistrationRequest
        {
            StudentId = student.Id,
            ClassroomId = classroomId,
            Status = ScheduleRegistrationRequest.PendingStatus
        });
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Registration request submitted and is waiting for approval.";
        return RedirectToAction(nameof(Register));
    }

    [Authorize(Roles = "Student")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unenroll(int classroomId)
    {
        var student = await GetOrCreateStudentAsync();
        if (student == null) return Challenge();

        var request = await _context.ScheduleRegistrationRequests
            .Where(item => item.StudentId == student.Id
                && item.ClassroomId == classroomId
                && item.Status == ScheduleRegistrationRequest.PendingStatus)
            .OrderByDescending(item => item.CreatedAt)
            .FirstOrDefaultAsync();
        if (request == null)
        {
            TempData["ErrorMessage"] = "Only pending registration requests can be cancelled.";
            return RedirectToAction(nameof(Register));
        }

        request.Status = ScheduleRegistrationRequest.CancelledStatus;
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Registration request cancelled successfully.";
        return RedirectToAction(nameof(Register));
    }

    [Authorize(Roles = "Admin,Lecturer")]
    [HttpGet]
    public async Task<IActionResult> RegistrationRequests(string? status)
    {
        var requests = _context.ScheduleRegistrationRequests
            .Include(request => request.Student)
            .Include(request => request.Classroom!)
                .ThenInclude(classroom => classroom.Schedules)
                    .ThenInclude(schedule => schedule.Course)
            .Include(request => request.Classroom!)
                .ThenInclude(classroom => classroom.Schedules)
                    .ThenInclude(schedule => schedule.Lecturer)
            .AsNoTracking();

        if (User.IsInRole("Lecturer") && !User.IsInRole("Admin"))
        {
            var lecturer = await GetCurrentLecturerAsync();
            if (lecturer == null) return Forbid();
            requests = requests.Where(request => request.Classroom != null
                && request.Classroom.Schedules.Any(schedule => schedule.LecturerId == lecturer.Id));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            requests = requests.Where(request => request.Status == status);
        }

        return View(new RegistrationRequestListViewModel
        {
            Status = status,
            Requests = await requests
                .OrderBy(request => request.Status == ScheduleRegistrationRequest.PendingStatus ? 0 : 1)
                .ThenByDescending(request => request.CreatedAt)
                .ToListAsync()
        });
    }

    [Authorize(Roles = "Admin,Lecturer")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveRegistration(int id)
    {
        var request = await _context.ScheduleRegistrationRequests
            .Include(item => item.Classroom!)
                .ThenInclude(classroom => classroom.Schedules)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (request == null) return NotFound();
        if (!await CanReviewRegistrationAsync(request)) return Forbid();
        if (request.Status != ScheduleRegistrationRequest.PendingStatus)
        {
            TempData["ErrorMessage"] = "Only pending registration requests can be approved.";
            return RedirectToAction(nameof(RegistrationRequests));
        }

        var classroom = request.Classroom!;
        if (await _context.ClassEnrollments.AnyAsync(item => item.StudentId == request.StudentId && item.ClassroomId == request.ClassroomId))
        {
            TempData["ErrorMessage"] = "The student is already enrolled in this class.";
            return RedirectToAction(nameof(RegistrationRequests));
        }

        if (await _context.ClassEnrollments.CountAsync(item => item.ClassroomId == request.ClassroomId) >= classroom.MaxStudents)
        {
            TempData["ErrorMessage"] = "The class is full; this request cannot be approved.";
            return RedirectToAction(nameof(RegistrationRequests));
        }

        var enrolledClassroomIds = await _context.ClassEnrollments
            .Where(item => item.StudentId == request.StudentId)
            .Select(item => item.ClassroomId)
            .ToListAsync();
        var existingSchedules = await _context.ClassSchedules
            .Where(schedule => enrolledClassroomIds.Contains(schedule.ClassroomId)
                && schedule.Status == ClassSchedule.ApprovedStatus)
            .AsNoTracking()
            .ToListAsync();
        if (classroom.Schedules.Where(schedule => schedule.Status == ClassSchedule.ApprovedStatus)
            .Any(candidate => existingSchedules.Any(existing => SchedulesOverlap(candidate, existing))))
        {
            TempData["ErrorMessage"] = "The request conflicts with one of the student's approved schedules.";
            return RedirectToAction(nameof(RegistrationRequests));
        }

        var reviewer = await _userManager.GetUserAsync(User);
        request.Status = ScheduleRegistrationRequest.ApprovedStatus;
        request.ReviewedAt = DateTime.UtcNow;
        request.ReviewedByUserId = reviewer?.Id;
        _context.ClassEnrollments.Add(new ClassEnrollment
        {
            StudentId = request.StudentId,
            ClassroomId = request.ClassroomId,
            EnrolledDate = DateTime.UtcNow.Date
        });
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Student registration request approved.";
        return RedirectToAction(nameof(RegistrationRequests));
    }

    [Authorize(Roles = "Admin,Lecturer")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectRegistration(int id, string? note)
    {
        var request = await _context.ScheduleRegistrationRequests.FirstOrDefaultAsync(item => item.Id == id);
        if (request == null) return NotFound();
        if (!await CanReviewRegistrationAsync(request)) return Forbid();
        if (request.Status != ScheduleRegistrationRequest.PendingStatus)
        {
            TempData["ErrorMessage"] = "Only pending registration requests can be rejected.";
            return RedirectToAction(nameof(RegistrationRequests));
        }

        var reviewer = await _userManager.GetUserAsync(User);
        request.Status = ScheduleRegistrationRequest.RejectedStatus;
        request.Note = string.IsNullOrWhiteSpace(note) ? request.Note : note.Trim();
        request.ReviewedAt = DateTime.UtcNow;
        request.ReviewedByUserId = reviewer?.Id;
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Student registration request rejected.";
        return RedirectToAction(nameof(RegistrationRequests));
    }

    private async Task<bool> CanReviewRegistrationAsync(ScheduleRegistrationRequest request)
    {
        if (User.IsInRole("Admin")) return true;
        var lecturer = await GetCurrentLecturerAsync();
        return lecturer != null && await _context.ClassSchedules.AnyAsync(schedule =>
            schedule.ClassroomId == request.ClassroomId && schedule.LecturerId == lecturer.Id);
    }

    private async Task<Lecturer?> GetCurrentLecturerAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        var email = user?.Email ?? User.Identity?.Name;
        return await _context.Lecturers.FirstOrDefaultAsync(item =>
            (user != null && item.UserId == user.Id) ||
            (!string.IsNullOrWhiteSpace(email) && item.Email.ToLower() == email.ToLower()));
    }

    private async Task<Student?> GetOrCreateStudentAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return null;

        var email = (user.Email ?? User.Identity?.Name ?? string.Empty).Trim();
        var student = await _context.Students.FirstOrDefaultAsync(item =>
            item.UserId == user.Id ||
            (!string.IsNullOrEmpty(email) && item.Email.ToLower() == email.ToLower()));

        if (student == null)
        {
            var claims = await _userManager.GetClaimsAsync(user);
            var displayName = claims.FirstOrDefault(claim => claim.Type == "DisplayName")?.Value
                ?? (!string.IsNullOrEmpty(email) ? email.Split('@')[0] : "Student");
            var studentEmail = string.IsNullOrEmpty(email) ? $"student-{user.Id}@local.invalid" : email;
            student = new Student
            {
                UserId = user.Id,
                FullName = displayName,
                Email = studentEmail,
                StudentCode = $"SV{DateTime.Now:yyMMddHHmmss}"
            };
            _context.Students.Add(student);
            await _context.SaveChangesAsync();
        }
        else if (string.IsNullOrWhiteSpace(student.UserId))
        {
            student.UserId = user.Id;
            await _context.SaveChangesAsync();
        }

        return student;
    }

    private static bool SchedulesOverlap(ClassSchedule first, ClassSchedule second)
    {
        var sameStudyDate = first.StudyDate.HasValue
            && second.StudyDate.HasValue
            && first.StudyDate.Value.Date == second.StudyDate.Value.Date;
        var sameDayOfWeek = first.DayOfWeek.HasValue
            && second.DayOfWeek.HasValue
            && first.DayOfWeek == second.DayOfWeek;

        return (sameStudyDate || sameDayOfWeek)
            && first.StartTime < second.EndTime
            && first.EndTime > second.StartTime;
    }

    private async Task<Dictionary<int, CourseAbsenceViewModel>> GetCourseStatsAsync(int studentId, IEnumerable<int> courseIds)
    {
        var courses = await _context.Courses
            .Where(course => courseIds.Contains(course.Id))
            .AsNoTracking()
            .ToDictionaryAsync(course => course.Id);

        var records = await _context.AttendanceRecords
            .Include(record => record.ClassSchedule)
            .Where(record => record.StudentId == studentId
                && record.Status == "Absent"
                && record.ClassSchedule != null
                && courseIds.Contains(record.ClassSchedule.CourseId))
            .AsNoTracking()
            .ToListAsync();

        return courses.Values.ToDictionary(course => course.Id, course =>
        {
            var absent = records
                .Where(record => record.ClassSchedule!.CourseId == course.Id)
                .Sum(record => record.Periods);

            return new CourseAbsenceViewModel
            {
                CourseId = course.Id,
                CourseName = course.CourseName,
                TotalAbsentPeriods = absent,
                TotalCoursePeriods = course.TotalPeriods,
                AbsencePercent = course.TotalPeriods > 0
                    ? Math.Round(absent * 100m / course.TotalPeriods, 2)
                    : 0,
                MaxAbsencePercent = course.MaxAbsencePercent
            };
        });
    }

    private static ScheduleItemViewModel ToItem(ClassSchedule schedule, CourseAbsenceViewModel? absence) => new()
    {
        Schedule = schedule,
        Classroom = schedule.Classroom!,
        CourseAbsence = absence
    };
}