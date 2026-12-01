using System.ComponentModel.DataAnnotations;
using Student_Management.Models;

namespace Student_Management.ViewModels;

public class LecturerScheduleListViewModel
{
    public string? Status { get; set; }
    public IList<ClassSchedule> Schedules { get; set; } = new List<ClassSchedule>();
    public IList<ScheduleChangeRequest> Requests { get; set; } = new List<ScheduleChangeRequest>();
}

public class RegistrationRequestListViewModel
{
    public string? Status { get; set; }
    public IList<ScheduleRegistrationRequest> Requests { get; set; } = new List<ScheduleRegistrationRequest>();
}

public class LecturerScheduleRequestViewModel
{
    public int? OriginalScheduleId { get; set; }

    [Required]
    public int ClassroomId { get; set; }

    [Required]
    public int CourseId { get; set; }

    public DayOfWeek? DayOfWeek { get; set; }
    public DateTime? StudyDate { get; set; }

    [Required, DataType(DataType.Time)]
    public TimeSpan StartTime { get; set; }

    [Required, DataType(DataType.Time)]
    public TimeSpan EndTime { get; set; }

    [Range(1, 100)]
    public int Periods { get; set; } = 1;

    [Required, StringLength(100)]
    public string Room { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Note { get; set; }

    public IList<Classroom> Classrooms { get; set; } = new List<Classroom>();
    public IList<Course> Courses { get; set; } = new List<Course>();
}

public class AdminScheduleRequestListViewModel
{
    public string? Status { get; set; }
    public IList<ClassSchedule> Schedules { get; set; } = new List<ClassSchedule>();
    public IList<ScheduleChangeRequest> Requests { get; set; } = new List<ScheduleChangeRequest>();
}
