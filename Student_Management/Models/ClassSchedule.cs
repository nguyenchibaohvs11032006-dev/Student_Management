using System.ComponentModel.DataAnnotations;

namespace Student_Management.Models;

public class ClassSchedule
{
    public const string PendingStatus = "Pending";
    public const string ApprovedStatus = "Approved";
    public const string CancelledStatus = "Cancelled";

    public int Id { get; set; }

    public int ClassroomId { get; set; }
    public Classroom? Classroom { get; set; }

    [Required, Display(Name = "Course")]
    public int CourseId { get; set; }
    public Course? Course { get; set; }

    [Display(Name = "Lecturer")]
    public int? LecturerId { get; set; }
    public Lecturer? Lecturer { get; set; }

    [Display(Name = "Day of week")]
    public DayOfWeek? DayOfWeek { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Study date")]
    public DateTime? StudyDate { get; set; }

    [Required]
    [Display(Name = "Start time")]
    public TimeSpan StartTime { get; set; }

    [Required]
    [Display(Name = "End time")]
    public TimeSpan EndTime { get; set; }

    [Range(1, 100)]
    public int Periods { get; set; } = 1;

    [Required, StringLength(100)]
    public string Room { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Note { get; set; }

    [Required, StringLength(20)]
    public string Status { get; set; } = ApprovedStatus;
}
