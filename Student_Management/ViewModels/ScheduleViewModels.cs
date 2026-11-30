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
