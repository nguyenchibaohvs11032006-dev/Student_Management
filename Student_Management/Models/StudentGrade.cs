using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace Student_Management.Models;

public class StudentGrade
{
    public int Id { get; set; }

    [Required]
    public int StudentId { get; set; }
    public Student? Student { get; set; }

    [Required]
    public int CourseId { get; set; }
    public Course? Course { get; set; }

    [Required]
    public int ClassroomId { get; set; }
    public Classroom? Classroom { get; set; }

    public GradeResult Result { get; set; } = GradeResult.Pending;

    [StringLength(1000)]
    public string? Feedback { get; set; }

    public bool IsLocked { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public string? UpdatedByUserId { get; set; }
    public IdentityUser? UpdatedByUser { get; set; }

    public bool IsPassed => Result.IsPassed();
}
