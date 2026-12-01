using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Student_Management.Attributes;

namespace Student_Management.Models;

public class Student
{
    public int Id { get; set; }

    [Required, StringLength(20)]
    public string StudentCode { get; set; } = string.Empty;

    [Required, StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [DataType(DataType.Date)]
    public DateTime? DateOfBirth { get; set; }

    [StringLength(30)]
    public string? Gender { get; set; }

    [Phone, StringLength(30)]
    [VnPhoneNumber]
    public string? PhoneNumber { get; set; }

    public string? UserId { get; set; }
    public IdentityUser? User { get; set; }
}
