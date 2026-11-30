using Student_Management.Models;

namespace Student_Management.Tests;

public class ScheduleTests
{
    [Fact]
    public void ClassSchedule_DefaultStatus_IsApproved()
    {
        var schedule = new ClassSchedule();

        Assert.Equal(ClassSchedule.ApprovedStatus, schedule.Status);
    }

    [Fact]
    public void ClassSchedule_StatusConstants_RepresentExpectedLifecycle()
    {
        Assert.Equal("Pending", ClassSchedule.PendingStatus);
        Assert.Equal("Approved", ClassSchedule.ApprovedStatus);
        Assert.Equal("Cancelled", ClassSchedule.CancelledStatus);
    }

    [Fact]
    public void ScheduleOverlap_SameRecurringDayAndOverlappingTime_ReturnsTrue()
    {
        var first = new ClassSchedule { DayOfWeek = DayOfWeek.Monday, StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(10) };
        var second = new ClassSchedule { DayOfWeek = DayOfWeek.Monday, StartTime = TimeSpan.FromHours(9), EndTime = TimeSpan.FromHours(11) };

        Assert.True(Overlaps(first, second));
    }

    [Fact]
    public void ScheduleOverlap_DifferentRecurringDays_ReturnsFalse()
    {
        var first = new ClassSchedule { DayOfWeek = DayOfWeek.Monday, StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(10) };
        var second = new ClassSchedule { DayOfWeek = DayOfWeek.Tuesday, StartTime = TimeSpan.FromHours(9), EndTime = TimeSpan.FromHours(11) };

        Assert.False(Overlaps(first, second));
    }

    [Fact]
    public void ScheduleOverlap_SameDateButAdjacentTimes_ReturnsFalse()
    {
        var date = new DateTime(2026, 1, 5);
        var first = new ClassSchedule { StudyDate = date, StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(10) };
        var second = new ClassSchedule { StudyDate = date, StartTime = TimeSpan.FromHours(10), EndTime = TimeSpan.FromHours(12) };

        Assert.False(Overlaps(first, second));
    }

    [Fact]
    public void ScheduleOverlap_SameRoomAndTimeWithOneCancelledSchedule_IsNotOperationalConflict()
    {
        var first = new ClassSchedule { Status = ClassSchedule.CancelledStatus, DayOfWeek = DayOfWeek.Monday, StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(10) };
        var second = new ClassSchedule { Status = ClassSchedule.ApprovedStatus, DayOfWeek = DayOfWeek.Monday, StartTime = TimeSpan.FromHours(9), EndTime = TimeSpan.FromHours(11) };

        Assert.False(first.Status == ClassSchedule.ApprovedStatus && second.Status == ClassSchedule.ApprovedStatus && Overlaps(first, second));
    }

    private static bool Overlaps(ClassSchedule first, ClassSchedule second)
    {
        var sameDate = first.StudyDate.HasValue && second.StudyDate.HasValue && first.StudyDate.Value.Date == second.StudyDate.Value.Date;
        var sameRecurringDay = !first.StudyDate.HasValue && !second.StudyDate.HasValue && first.DayOfWeek == second.DayOfWeek;
        return (sameDate || sameRecurringDay) && first.StartTime < second.EndTime && second.StartTime < first.EndTime;
    }
}
