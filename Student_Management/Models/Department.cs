using System.ComponentModel.DataAnnotations;

namespace Student_Management.Models;

public class Department
{
    public int Id { get; set; }

    [Required, StringLength(30)]
    public string Code { get; set; } = string.Empty;

    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;

    public ICollection<Lecturer> Lecturers { get; set; } = new List<Lecturer>();
}
