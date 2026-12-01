using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Student_Management.Attributes;

namespace Student_Management.Models;

public class Lecturer
{
    public int Id { get; set; }

    [Required, StringLength(20)]
    public string LecturerCode { get; set; } = string.Empty;

    [Required, StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [StringLength(150)]
    public string? Department { get; set; }

    public int? DepartmentId { get; set; }
    public Department? DepartmentReference { get; set; }

    [Phone, StringLength(30)]
    [VnPhoneNumber]
    public string? PhoneNumber { get; set; }

    public string? UserId { get; set; }
    public IdentityUser? User { get; set; }
    public ICollection<Course> Courses { get; set; } = new List<Course>();
    public ICollection<LecturerCourse> LecturerCourses { get; set; } = new List<LecturerCourse>();
}
