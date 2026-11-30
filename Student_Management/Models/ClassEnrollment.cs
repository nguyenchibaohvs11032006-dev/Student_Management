using System.ComponentModel.DataAnnotations;

namespace Student_Management.Models;

public class ClassEnrollment
{
    public int Id { get; set; }

    public int ClassroomId { get; set; }
    public Classroom? Classroom { get; set; }

    public int StudentId { get; set; }
    public Student? Student { get; set; }

    [DataType(DataType.Date)]
    public DateTime EnrolledDate { get; set; } = DateTime.UtcNow.Date;

}
