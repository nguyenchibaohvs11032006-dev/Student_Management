using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Student_Management.Data;
using Student_Management.Models;
using Student_Management.ViewModels;

namespace Student_Management.Controllers;

[Authorize(Roles = "Admin")]
public class AdminScheduleRequestsController : Controller
{
    private readonly ApplicationDbContext _context;
    public AdminScheduleRequestsController(ApplicationDbContext context) => _context = context;

    public async Task<IActionResult> Index(string? status)
    {
        var schedules = _context.ClassSchedules
            .Include(item => item.Classroom)
            .Include(item => item.Course)
            .Include(item => item.Lecturer)
            .AsNoTracking();

        var requests = _context.ScheduleChangeRequests
            .Include(item => item.Lecturer)
            .Include(item => item.Classroom)
            .Include(item => item.Course)
            .Include(item => item.OriginalSchedule)
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(status))
        {
            schedules = schedules.Where(item => item.Status == status);
            requests = requests.Where(item => item.Status == status);
        }

        return View(new AdminScheduleRequestListViewModel
        {
            Status = status,
            Schedules = await schedules
                .OrderBy(item => item.Status == ClassSchedule.PendingStatus ? 0 : 1)
                .ThenBy(item => item.StartTime)
                .ToListAsync(),
            Requests = await requests
                .OrderBy(item => item.Status == ClassSchedule.PendingStatus ? 0 : 1)
                .ThenByDescending(item => item.CreatedAt)
                .ToListAsync()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id)
    {
        var request = await _context.ScheduleChangeRequests.FirstOrDefaultAsync(item => item.Id == id);
        if (request == null) return NotFound();
        if (request.Status != ClassSchedule.PendingStatus) return RedirectToAction(nameof(Index));

        if (await HasConflictAsync(request))
        {
            TempData["ErrorMessage"] = "The request conflicts with another approved lecturer or room schedule.";
            return RedirectToAction(nameof(Index));
        }

        if (request.OriginalScheduleId.HasValue)
        {
            var original = await _context.ClassSchedules.FirstOrDefaultAsync(item => item.Id == request.OriginalScheduleId.Value);
            if (original == null)
            {
                request.Status = ClassSchedule.CancelledStatus;
            }
            else
            {
                original.ClassroomId = request.ClassroomId;
                original.CourseId = request.CourseId;
                original.LecturerId = request.LecturerId;
                original.DayOfWeek = request.DayOfWeek;
                original.StudyDate = request.StudyDate;
                original.StartTime = request.StartTime;
                original.EndTime = request.EndTime;
                original.Periods = request.Periods;
                original.Room = request.Room;
                original.Note = request.Note;
                original.Status = ClassSchedule.ApprovedStatus;
            }
        }
        else
        {
            _context.ClassSchedules.Add(new ClassSchedule
            {
                ClassroomId = request.ClassroomId,
                CourseId = request.CourseId,
                LecturerId = request.LecturerId,
                DayOfWeek = request.DayOfWeek,
                StudyDate = request.StudyDate,
                StartTime = request.StartTime,
                EndTime = request.EndTime,
                Periods = request.Periods,
                Room = request.Room,
                Note = request.Note,
                Status = ClassSchedule.ApprovedStatus
            });
        }

        request.Status = ClassSchedule.ApprovedStatus;
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Schedule request approved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var request = await _context.ScheduleChangeRequests.FirstOrDefaultAsync(item => item.Id == id);
        if (request == null) return NotFound();

        request.Status = ClassSchedule.CancelledStatus;
        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Schedule request cancelled.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<bool> HasConflictAsync(ScheduleChangeRequest request)
    {
        var room = request.Room?.Trim();

        var candidates = await _context.ClassSchedules
            .AsNoTracking()
            .Where(item => item.Status == ClassSchedule.ApprovedStatus
                && (!request.OriginalScheduleId.HasValue || item.Id != request.OriginalScheduleId.Value)
                && (item.LecturerId == request.LecturerId || (!string.IsNullOrWhiteSpace(room) && item.Room == room))
                && item.StartTime < request.EndTime
                && request.StartTime < item.EndTime)
            .ToListAsync();

        return candidates.Any(item =>
            SameDay(item.DayOfWeek, item.StudyDate, request.DayOfWeek, request.StudyDate));
    }

    private static bool SameDay(DayOfWeek? day1, DateTime? date1, DayOfWeek? day2, DateTime? date2) =>
        (date1.HasValue && date2.HasValue && date1.Value.Date == date2.Value.Date) ||
        (!date1.HasValue && !date2.HasValue && day1 == day2);
}