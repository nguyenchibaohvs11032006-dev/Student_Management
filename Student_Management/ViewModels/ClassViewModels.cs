using System.ComponentModel.DataAnnotations;
using Student_Management.Models;

namespace Student_Management.ViewModels;

public class ClassDetailsViewModel
{
    public Classroom Classroom { get; set; } = new();
    public IList<Student> AvailableStudents { get; set; } = new List<Student>();
    public IList<ClassStudentAttendanceViewModel> StudentAttendance { get; set; } = new List<ClassStudentAttendanceViewModel>();
}

public class CourseAbsenceViewModel
{
    public int CourseId { get; set; }
    public string CourseName { get; set; } = string.Empty;
    public int TotalAbsentPeriods { get; set; }
    public int TotalCoursePeriods { get; set; }
    public decimal AbsencePercent { get; set; }
    public decimal MaxAbsencePercent { get; set; }
    public string Status => AbsencePercent > MaxAbsencePercent ? "Failed" : "Active";
}

public class ClassStudentAttendanceViewModel
{
    public int StudentId { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public IList<CourseAbsenceViewModel> Courses { get; set; } = new List<CourseAbsenceViewModel>();
}

public class EnrollStudentsViewModel
{
    public int ClassroomId { get; set; }
    [Display(Name = "Students")]
    public List<int> StudentIds { get; set; } = new();
}

public class ClassScheduleViewModel
{
    public int ClassroomId { get; set; }
    public int Id { get; set; }

    [Required]
    public int CourseId { get; set; }

    public int? LecturerId { get; set; }

    [Display(Name = "Day of week")]
    public DayOfWeek? DayOfWeek { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Study date")]
    public DateTime? StudyDate { get; set; }

    [Required, DataType(DataType.Time)]
    [Display(Name = "Start time")]
    public TimeSpan StartTime { get; set; }

    [Required, DataType(DataType.Time)]
    [Display(Name = "End time")]
    public TimeSpan EndTime { get; set; }

    [Range(1, 100)]
    public int Periods { get; set; } = 1;

    [Required, StringLength(100)]
    public string Room { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Note { get; set; }
}

public class WeeklyScheduleViewModel : ClassScheduleViewModel
{
    [Required, MinLength(1)]
    public List<DayOfWeek> DaysOfWeek { get; set; } = new();
}
