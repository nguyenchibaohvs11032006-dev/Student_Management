using Student_Management.ViewModels;

namespace Student_Management.Tests;

public class AttendanceTests
{
    [Fact]
    public void AttendanceRow_WithAbsentPeriodsWithinThreshold_IsActive()
    {
        var row = new AttendanceRowViewModel
        {
            TotalAbsentPeriods = 2,
            AbsencePercent = Math.Round(2 * 100m / 30, 2),
            MaxAbsencePercent = 20m
        };

        Assert.Equal(6.67m, row.AbsencePercent);
        Assert.Equal("Active", row.CourseStatus);
    }

    [Fact]
    public void AttendanceRow_WhenAbsencePercentExceedsThreshold_IsFailed()
    {
        var row = new AttendanceRowViewModel
        {
            TotalAbsentPeriods = 7,
            AbsencePercent = Math.Round(7 * 100m / 30, 2),
            MaxAbsencePercent = 20m
        };

        Assert.Equal(23.33m, row.AbsencePercent);
        Assert.Equal("Failed", row.CourseStatus);
    }

    [Fact]
    public void AttendanceRow_DefaultPeriods_IsOne()
    {
        var row = new AttendanceRowViewModel();

        Assert.Equal(1, row.Periods);
    }

    [Fact]
    public void AttendanceRow_WhenAbsenceEqualsThreshold_RemainsActive()
    {
        var row = new AttendanceRowViewModel
        {
            AbsencePercent = 20m,
            MaxAbsencePercent = 20m
        };

        Assert.Equal("Active", row.CourseStatus);
    }
}
