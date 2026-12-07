using System.ComponentModel.DataAnnotations;
using Student_Management.Models;

namespace Student_Management.ViewModels;

public class StudentGradeListItemViewModel
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public int CourseId { get; set; }
    public string CourseCode { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public int ClassroomId { get; set; }
    public string ClassCode { get; set; } = string.Empty;
    public GradeResult Result { get; set; }
    public string ResultCode => Result.ToCode();
    public bool IsPassed => Result.IsPassed();
    public string? Feedback { get; set; }
    public bool IsLocked { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string? UpdatedByName { get; set; }
}

public class StudentGradeIndexViewModel
{
    public string? Search { get; set; }
    public GradeResult? Result { get; set; }
    public IList<StudentGradeListItemViewModel> Grades { get; set; } = new List<StudentGradeListItemViewModel>();
    public IList<StudentGradeEntryTargetViewModel> EntryTargets { get; set; } = new List<StudentGradeEntryTargetViewModel>();
}

public class StudentGradeEntryTargetViewModel
{
    public int StudentId { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public int CourseId { get; set; }
    public string CourseCode { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public int ClassroomId { get; set; }
    public string ClassCode { get; set; } = string.Empty;
}

public class StudentGradeEditViewModel
{
    public int Id { get; set; }

    [Required]
    public int StudentId { get; set; }

    [Required]
    public int CourseId { get; set; }

    [Required]
    public int ClassroomId { get; set; }

    [Required]
    [EnumDataType(typeof(GradeResult))]
    [Display(Name = "Result")]
    public GradeResult Result { get; set; } = GradeResult.Pending;

    [StringLength(1000)]
    [Display(Name = "Feedback")]
    public string? Feedback { get; set; }

    public bool IsLocked { get; set; }

    public string StudentName { get; set; } = string.Empty;
    public string StudentCode { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public string ClassCode { get; set; } = string.Empty;
}

public class StudentGradeFilterViewModel
{
    public string? Search { get; set; }
    public GradeResult? Result { get; set; }
    public int? CourseId { get; set; }
    public int? ClassroomId { get; set; }
    public int? StudentId { get; set; }
}
