using System.ComponentModel.DataAnnotations;
using Student_Management.Models;

namespace Student_Management.ViewModels;

public class ClassDetailsViewModel
{
    public Classroom Classroom { get; set; } = new();
    public IList<Student> AvailableStudents { get; set; } = new List<Student>();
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
