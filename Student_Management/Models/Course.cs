using System.ComponentModel.DataAnnotations;

namespace Student_Management.Models;

public class Course
{
    public int Id { get; set; }

    [Required, StringLength(20)]
    public string CourseCode { get; set; } = string.Empty;

    [Required, StringLength(200)]
    public string CourseName { get; set; } = string.Empty;

    [Range(1, 10)]
    public int Credits { get; set; }

    [Range(1, 1000)]
    [Display(Name = "Total periods")]
    public int TotalPeriods { get; set; } = 30;

    [Range(0, 100)]
    [Display(Name = "Maximum absence percentage")]
    public decimal MaxAbsencePercent { get; set; } = 20;

    [Display(Name = "Lecturer")]
    public int LecturerId { get; set; }

    public Lecturer? Lecturer { get; set; }
    public ICollection<LecturerCourse> LecturerCourses { get; set; } = new List<LecturerCourse>();
}
