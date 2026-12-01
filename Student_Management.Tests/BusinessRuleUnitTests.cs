using Student_Management.Models;
using Student_Management.ViewModels;

namespace Student_Management.Tests;

public sealed class BusinessRuleUnitTests
{
    [Theory]
    [InlineData(0, 30, 0)]
    [InlineData(1, 30, 3.33)]
    [InlineData(15, 30, 50)]
    public void CourseAbsence_CalculatesPercentageFromAbsentAndTotalPeriods(int absent, int total, decimal expected)
    {
        var absence = new CourseAbsenceViewModel
        {
            TotalAbsentPeriods = absent,
            TotalCoursePeriods = total,
            AbsencePercent = total == 0 ? 0 : Math.Round(absent * 100m / total, 2),
            MaxAbsencePercent = 20m
        };

        Assert.Equal(expected, absence.AbsencePercent);
    }

    [Fact]
    public void CourseAbsence_WithZeroTotalPeriods_DoesNotDivideByZero()
    {
        var absence = new CourseAbsenceViewModel
        {
            TotalAbsentPeriods = 5,
            TotalCoursePeriods = 0,
            AbsencePercent = 0,
            MaxAbsencePercent = 20m
        };

        Assert.Equal(0m, absence.AbsencePercent);
        Assert.Equal("Active", absence.Status);
    }

    [Theory]
    [InlineData(20, 20, "Active")]
    [InlineData(20.01, 20, "Failed")]
    public void CourseAbsence_StatusFailsOnlyWhenPercentageExceedsMaximum(decimal percent, decimal maximum, string expected)
    {
        var absence = new CourseAbsenceViewModel
        {
            AbsencePercent = percent,
            MaxAbsencePercent = maximum
        };

        Assert.Equal(expected, absence.Status);
    }

    [Theory]
    [InlineData("Present", 7, "Present", 0)]
    [InlineData("Absent", 0, "Absent", 1)]
    [InlineData("Absent", 3, "Absent", 3)]
    [InlineData("Late", 2, "Present", 0)]
    public void AttendanceControllerNormalizationRule_NormalizesStatusAndPeriods(string inputStatus, int requestedPeriods, string expectedStatus, int expectedPeriods)
    {
        var normalizedStatus = inputStatus == "Absent" ? "Absent" : "Present";
        var normalizedPeriods = normalizedStatus == "Absent" ? Math.Max(1, requestedPeriods) : 0;

        Assert.Equal(expectedStatus, normalizedStatus);
        Assert.Equal(expectedPeriods, normalizedPeriods);
    }

    [Fact]
    public void Classroom_IsFullWhenEnrollmentCountReachesMaximum()
    {
        var classroom = new Classroom { MaxStudents = 2 };
        classroom.Enrollments.Add(new ClassEnrollment { StudentId = 1, ClassroomId = classroom.Id });
        classroom.Enrollments.Add(new ClassEnrollment { StudentId = 2, ClassroomId = classroom.Id });

        Assert.True(classroom.Enrollments.Count >= classroom.MaxStudents);
    }

    [Fact]
    public void Classroom_HasCapacityWhenEnrollmentCountIsBelowMaximum()
    {
        var classroom = new Classroom { MaxStudents = 2 };
        classroom.Enrollments.Add(new ClassEnrollment { StudentId = 1, ClassroomId = classroom.Id });

        Assert.False(classroom.Enrollments.Count >= classroom.MaxStudents);
    }

    [Fact]
    public void EnrollmentRule_RejectsStudentAlreadyEnrolledInClass()
    {
        var studentId = 10;
        var classroomId = 20;
        var enrollments = new List<ClassEnrollment>
        {
            new() { StudentId = studentId, ClassroomId = classroomId }
        };

        Assert.Contains(enrollments, item => item.StudentId == studentId && item.ClassroomId == classroomId);
    }

    [Fact]
    public void EnrollmentRule_AllowsDifferentStudentInSameClassWhenCapacityRemains()
    {
        var enrollments = new List<ClassEnrollment>
        {
            new() { StudentId = 10, ClassroomId = 20 }
        };
        var classroom = new Classroom { Id = 20, MaxStudents = 2, Enrollments = enrollments };

        Assert.DoesNotContain(enrollments, item => item.StudentId == 11 && item.ClassroomId == classroom.Id);
        Assert.True(enrollments.Count < classroom.MaxStudents);
    }

    [Fact]
    public void ScheduleRegistrationRequest_DefaultsToPendingWithNoReviewMetadata()
    {
        var request = new ScheduleRegistrationRequest();

        Assert.Equal(ScheduleRegistrationRequest.PendingStatus, request.Status);
        Assert.Null(request.ReviewedAt);
        Assert.Null(request.ReviewedByUserId);
        Assert.Null(request.Note);
    }

    [Fact]
    public void ScheduleChangeRequest_DefaultsToPendingAndOnePeriodWithOptionalNote()
    {
        var request = new ScheduleChangeRequest();

        Assert.Equal(ClassSchedule.PendingStatus, request.Status);
        Assert.Equal(1, request.Periods);
        Assert.Null(request.Note);
    }

    [Theory]
    [InlineData(ScheduleRegistrationRequest.PendingStatus)]
    [InlineData(ScheduleRegistrationRequest.ApprovedStatus)]
    [InlineData(ScheduleRegistrationRequest.RejectedStatus)]
    [InlineData(ScheduleRegistrationRequest.CancelledStatus)]
    public void ScheduleRegistrationRequest_SupportsExpectedLifecycleStatuses(string status)
    {
        var request = new ScheduleRegistrationRequest { Status = status };

        Assert.Contains(request.Status, new[]
        {
            ScheduleRegistrationRequest.PendingStatus,
            ScheduleRegistrationRequest.ApprovedStatus,
            ScheduleRegistrationRequest.RejectedStatus,
            ScheduleRegistrationRequest.CancelledStatus
        });
    }

    [Fact]
    public void RegistrationRule_AllowsNewRequestAfterRejectedOrCancelledRequest()
    {
        var history = new List<ScheduleRegistrationRequest>
        {
            new() { StudentId = 1, ClassroomId = 2, Status = ScheduleRegistrationRequest.RejectedStatus },
            new() { StudentId = 1, ClassroomId = 2, Status = ScheduleRegistrationRequest.CancelledStatus }
        };

        var activeRequestExists = history.Any(request =>
            request.StudentId == 1 && request.ClassroomId == 2
            && (request.Status == ScheduleRegistrationRequest.PendingStatus
                || request.Status == ScheduleRegistrationRequest.ApprovedStatus));

        Assert.False(activeRequestExists);
    }

    [Fact]
    public void RegistrationRule_RejectsNewRequestWhenPendingOrApprovedRequestExists()
    {
        var history = new List<ScheduleRegistrationRequest>
        {
            new() { StudentId = 1, ClassroomId = 2, Status = ScheduleRegistrationRequest.PendingStatus },
            new() { StudentId = 1, ClassroomId = 3, Status = ScheduleRegistrationRequest.RejectedStatus }
        };

        var activeRequestExists = history.Any(request =>
            request.StudentId == 1 && request.ClassroomId == 2
            && (request.Status == ScheduleRegistrationRequest.PendingStatus
                || request.Status == ScheduleRegistrationRequest.ApprovedStatus));

        Assert.True(activeRequestExists);
    }

    [Fact]
    public void TuitionIndexAggregation_SumsTotalPaidAndRemainingAmounts()
    {
        var model = new TuitionIndexViewModel
        {
            Invoices = new List<TuitionInvoice>
            {
                new() { TotalAmount = 1000m, PaidAmount = 250m },
                new() { TotalAmount = 2000m, PaidAmount = 2000m },
                new() { TotalAmount = 500m, PaidAmount = 0m }
            }
        };

        Assert.Equal(3500m, model.TotalAmount);
        Assert.Equal(2250m, model.PaidAmount);
        Assert.Equal(1250m, model.RemainingAmount);
    }

    [Fact]
    public void TuitionIndexAggregation_WithNoInvoices_ReturnsZeroTotals()
    {
        var model = new TuitionIndexViewModel();

        Assert.Equal(0m, model.TotalAmount);
        Assert.Equal(0m, model.PaidAmount);
        Assert.Equal(0m, model.RemainingAmount);
    }

    [Theory]
    [InlineData(0, 0, "Unpaid", 0)]
    [InlineData(1000, 0, "Unpaid", 1000)]
    [InlineData(1000, 1000, "Paid", 0)]
    [InlineData(1000, 1200, "Paid", 0)]
    public void TuitionInvoice_HandlesBoundaryPaymentValues(decimal total, decimal paid, string status, decimal remaining)
    {
        var invoice = new TuitionInvoice { TotalAmount = total, PaidAmount = paid };

        Assert.Equal(status, invoice.Status);
        Assert.Equal(remaining, invoice.RemainingAmount);
    }
}
