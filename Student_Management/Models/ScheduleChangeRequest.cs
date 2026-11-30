using System.ComponentModel.DataAnnotations;

namespace Student_Management.Models;

public class ScheduleChangeRequest
{
    public int Id { get; set; }

    [Required]
    public int LecturerId { get; set; }
    public Lecturer? Lecturer { get; set; }

    public int? OriginalScheduleId { get; set; }
    public ClassSchedule? OriginalSchedule { get; set; }

    [Required]
    public int ClassroomId { get; set; }
    public Classroom? Classroom { get; set; }

    [Required]
    public int CourseId { get; set; }
    public Course? Course { get; set; }

    public DayOfWeek? DayOfWeek { get; set; }
    public DateTime? StudyDate { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }

    [Range(1, 100)]
    public int Periods { get; set; } = 1;

    [Required, StringLength(100)]
    public string Room { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Note { get; set; }

    [Required, StringLength(20)]
    public string Status { get; set; } = ClassSchedule.PendingStatus;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
