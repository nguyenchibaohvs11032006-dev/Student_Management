using System.ComponentModel.DataAnnotations;
using Student_Management.Attributes;
using Student_Management.Models;

namespace Student_Management.ViewModels;

public class LecturerFormViewModel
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

    [Phone, StringLength(30)]
    [VnPhoneNumber]
    public string? PhoneNumber { get; set; }

    public List<int> CourseIds { get; set; } = new();
    public IList<Course> Courses { get; set; } = new List<Course>();
    public IList<Department> Departments { get; set; } = new List<Department>();
}

public class AttendanceRowViewModel
{
    public int StudentId { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string Status { get; set; } = "Present";
    public int Periods { get; set; } = 1;
    public string? Note { get; set; }
    public int TotalAbsentPeriods { get; set; }
    public decimal AbsencePercent { get; set; }
    public decimal MaxAbsencePercent { get; set; }
    public string CourseStatus => AbsencePercent > MaxAbsencePercent ? "Failed" : "Active";
}

public class AttendanceSessionViewModel
{
    public int ClassroomId { get; set; }
    public int? ClassScheduleId { get; set; }
    public string ClassCode { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public int TotalCoursePeriods { get; set; }
    public decimal MaxAbsencePercent { get; set; }
    public DateTime AttendanceDate { get; set; } = DateTime.Today;
    public IList<ClassSchedule> Schedules { get; set; } = new List<ClassSchedule>();
    public IList<AttendanceRowViewModel> Rows { get; set; } = new List<AttendanceRowViewModel>();
}

public class AttendanceClassViewModel
{
    public Classroom Classroom { get; set; } = new();
    public int AttendanceCount { get; set; }
}
