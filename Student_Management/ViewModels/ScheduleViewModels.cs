using Student_Management.Models;

namespace Student_Management.ViewModels;

public class ScheduleItemViewModel
{
    public ClassSchedule Schedule { get; set; } = new();
    public Classroom Classroom { get; set; } = new();
    public ClassEnrollment? Enrollment { get; set; }
    public CourseAbsenceViewModel? CourseAbsence { get; set; }
}

public class MyScheduleViewModel
{
    public string ProfileName { get; set; } = string.Empty;
    public string ProfileType { get; set; } = string.Empty;
    public IList<ScheduleItemViewModel> Items { get; set; } = new List<ScheduleItemViewModel>();
}

public class ScheduleRegistrationViewModel
{
    public string? Search { get; set; }
    public IList<ClassRegistrationItemViewModel> Classes { get; set; } = new List<ClassRegistrationItemViewModel>();
    public IList<ScheduleRegistrationRequest> Requests { get; set; } = new List<ScheduleRegistrationRequest>();
}

public class ClassRegistrationItemViewModel
{
    public Classroom Classroom { get; set; } = new();
    public IList<ClassSchedule> Schedules { get; set; } = new List<ClassSchedule>();
    public int EnrollmentCount { get; set; }
    public bool IsEnrolled { get; set; }
    public ScheduleRegistrationRequest? ActiveRequest { get; set; }
}
