using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace Student_Management.Models;

public class ScheduleRegistrationRequest
{
    public const string PendingStatus = "Pending";
    public const string ApprovedStatus = "Approved";
    public const string RejectedStatus = "Rejected";
    public const string CancelledStatus = "Cancelled";

    public int Id { get; set; }

    [Required]
    public int StudentId { get; set; }
    public Student? Student { get; set; }

    [Required]
    public int ClassroomId { get; set; }
    public Classroom? Classroom { get; set; }

    [Required, StringLength(20)]
    public string Status { get; set; } = PendingStatus;

    [StringLength(500)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; set; }
    public string? ReviewedByUserId { get; set; }
    public IdentityUser? ReviewedByUser { get; set; }
}
