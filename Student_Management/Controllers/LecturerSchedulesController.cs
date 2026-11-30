using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Student_Management.Data;
using Student_Management.Models;
using Student_Management.ViewModels;

namespace Student_Management.Controllers;

[Authorize(Roles = "Lecturer")]
public class LecturerSchedulesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<IdentityUser> _userManager;

    public LecturerSchedulesController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(string? status)
    {
        var lecturer = await GetCurrentLecturerAsync();
        if (lecturer == null) return Forbid();

        var schedules = _context.ClassSchedules
            .Include(item => item.Classroom).Include(item => item.Course)
            .Where(item => item.LecturerId == lecturer.Id).AsNoTracking();
        var requests = _context.ScheduleChangeRequests
            .Include(item => item.Classroom).Include(item => item.Course).Include(item => item.OriginalSchedule)
            .Where(item => item.LecturerId == lecturer.Id).AsNoTracking();
        ApplyStatusFilter(ref schedules, status);
        requests = ApplyRequestStatusFilter(requests, status);
        return View(new LecturerScheduleListViewModel
        {
            Status = status,
            Schedules = await schedules.OrderBy(item => item.StudyDate ?? DateTime.MaxValue).ThenBy(item => item.StartTime).ToListAsync(),
            Requests = await requests.OrderByDescending(item => item.CreatedAt).ToListAsync()
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create() => View(await LoadFormAsync(new LecturerScheduleRequestViewModel()));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(LecturerScheduleRequestViewModel model)
    {
        var lecturer = await GetCurrentLecturerAsync();
        if (lecturer == null) return Forbid();
        ValidateTime(model);
        if (await HasConflictAsync(lecturer.Id, model, null)) ModelState.AddModelError(string.Empty, "The lecturer or room has a conflicting schedule.");
        if (!ModelState.IsValid) return View(await LoadFormAsync(model));

        _context.ScheduleChangeRequests.Add(ToRequest(model, lecturer.Id));
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Teaching schedule request submitted for approval.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Change(int id)
    {
        var lecturer = await GetCurrentLecturerAsync();
        var schedule = lecturer == null ? null : await _context.ClassSchedules.FirstOrDefaultAsync(item => item.Id == id && item.LecturerId == lecturer.Id);
        if (schedule == null) return NotFound();
        return View("Create", await LoadFormAsync(new LecturerScheduleRequestViewModel
        {
            OriginalScheduleId = schedule.Id,
            ClassroomId = schedule.ClassroomId,
            CourseId = schedule.CourseId,
            DayOfWeek = schedule.DayOfWeek,
            StudyDate = schedule.StudyDate,
            StartTime = schedule.StartTime,
            EndTime = schedule.EndTime,
            Periods = schedule.Periods,
            Room = schedule.Room,
            Note = schedule.Note
        }));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Change(LecturerScheduleRequestViewModel model)
    {
        var lecturer = await GetCurrentLecturerAsync();
        if (lecturer == null || !model.OriginalScheduleId.HasValue) return Forbid();
        var original = await _context.ClassSchedules.FirstOrDefaultAsync(item => item.Id == model.OriginalScheduleId && item.LecturerId == lecturer.Id);
        if (original == null) return NotFound();
        ValidateTime(model);
        if (await HasConflictAsync(lecturer.Id, model, original.Id)) ModelState.AddModelError(string.Empty, "The lecturer or room has a conflicting schedule.");
        if (!ModelState.IsValid) return View("Create", await LoadFormAsync(model));

        _context.ScheduleChangeRequests.Add(ToRequest(model, lecturer.Id));
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Schedule change request submitted for approval.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<Lecturer?> GetCurrentLecturerAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        var email = user?.Email ?? User.Identity?.Name;
        return await _context.Lecturers.FirstOrDefaultAsync(item =>
            (user != null && item.UserId == user.Id) ||
            (item.UserId == null && email != null && item.Email == email));
    }

    private async Task<LecturerScheduleRequestViewModel> LoadFormAsync(LecturerScheduleRequestViewModel model)
    {
        model.Classrooms = await _context.Classrooms.OrderBy(item => item.ClassCode).ToListAsync();
        model.Courses = await _context.Courses.OrderBy(item => item.CourseCode).ToListAsync();
        return model;
    }

    private async Task<bool> HasConflictAsync(int lecturerId, LecturerScheduleRequestViewModel model, int? ignoredScheduleId)
    {
        var room = model.Room?.Trim();

        var candidates = await _context.ClassSchedules
            .AsNoTracking()
            .Where(item => item.Status == ClassSchedule.ApprovedStatus
                && (!ignoredScheduleId.HasValue || item.Id != ignoredScheduleId.Value)
                && (item.LecturerId == lecturerId || (!string.IsNullOrWhiteSpace(room) && item.Room == room))
                && item.StartTime < model.EndTime
                && model.StartTime < item.EndTime)
            .ToListAsync();

        return candidates.Any(item =>
            SameDay(item.DayOfWeek, item.StudyDate, model.DayOfWeek, model.StudyDate));
    }

    private static bool SameDay(DayOfWeek? day1, DateTime? date1, DayOfWeek? day2, DateTime? date2) =>
        (date1.HasValue && date2.HasValue && date1.Value.Date == date2.Value.Date) ||
        (!date1.HasValue && !date2.HasValue && day1 == day2);

    private static void ApplyStatusFilter(ref IQueryable<ClassSchedule> query, string? status)
    {
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(item => item.Status == status);
    }

    private static IQueryable<ScheduleChangeRequest> ApplyRequestStatusFilter(IQueryable<ScheduleChangeRequest> query, string? status) =>
        string.IsNullOrWhiteSpace(status) ? query : query.Where(item => item.Status == status);

    private void ValidateTime(LecturerScheduleRequestViewModel model)
    {
        if (model.DayOfWeek == null && model.StudyDate == null) ModelState.AddModelError(string.Empty, "Specify a day or date.");
        if (model.EndTime <= model.StartTime) ModelState.AddModelError(nameof(model.EndTime), "End time must be after start time.");
    }

    private static ScheduleChangeRequest ToRequest(LecturerScheduleRequestViewModel model, int lecturerId) => new()
    {
        LecturerId = lecturerId,
        OriginalScheduleId = model.OriginalScheduleId,
        ClassroomId = model.ClassroomId,
        CourseId = model.CourseId,
        DayOfWeek = model.DayOfWeek,
        StudyDate = model.StudyDate,
        StartTime = model.StartTime,
        EndTime = model.EndTime,
        Periods = model.Periods,
        Room = model.Room.Trim(),
        Note = model.Note?.Trim(),
        Status = ClassSchedule.PendingStatus
    };
}