using System.ComponentModel.DataAnnotations;

namespace Student_Management.Models;

public class AttendanceRecord
{
    public int Id { get; set; }

    public int ClassroomId { get; set; }
    public Classroom? Classroom { get; set; }

    public int? ClassScheduleId { get; set; }
    public ClassSchedule? ClassSchedule { get; set; }

    [DataType(DataType.Date)]
    public DateTime AttendanceDate { get; set; } = DateTime.UtcNow.Date;

    public int StudentId { get; set; }
    public Student? Student { get; set; }

    [Required, StringLength(20)]
    public string Status { get; set; } = "Present";

    [Range(0, 100)]
    public int Periods { get; set; }

    [StringLength(500)]
    public string? Note { get; set; }
}
