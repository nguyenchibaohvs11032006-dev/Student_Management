using System.ComponentModel.DataAnnotations;

namespace Student_Management.Models;

public class Classroom
{
    public int Id { get; set; }

    [Required, StringLength(30)]
    public string ClassCode { get; set; } = string.Empty;

    [Display(Name = "Course")]
    public int CourseId { get; set; }
    public Course? Course { get; set; }

    [Display(Name = "Lecturer")]
    public int LecturerId { get; set; }
    public Lecturer? Lecturer { get; set; }

    [Range(1, 200)]
    [Display(Name = "Maximum students")]
    public int MaxStudents { get; set; } = 30;

    public ICollection<ClassEnrollment> Enrollments { get; set; } = new List<ClassEnrollment>();
    public ICollection<ClassSchedule> Schedules { get; set; } = new List<ClassSchedule>();
}
