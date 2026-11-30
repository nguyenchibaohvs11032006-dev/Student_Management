using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Student_Management.Models;

public class TuitionInvoice
{
    public int Id { get; set; }

    [Required]
    public int StudentId { get; set; }
    public Student? Student { get; set; }

    [Required, StringLength(100)]
    public string TermName { get; set; } = string.Empty;

    [Range(0, 1000000000000)]
    public decimal TotalAmount { get; set; }

    [Range(0, 1000000000000)]
    public decimal PaidAmount { get; set; }

    [DataType(DataType.Date)]
    public DateTime? DueDate { get; set; }

    [StringLength(500)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<TuitionPayment> Payments { get; set; } = new List<TuitionPayment>();

    [NotMapped]
    public decimal RemainingAmount => Math.Max(0, TotalAmount - PaidAmount);

    [NotMapped]
    public string Status => PaidAmount <= 0 ? "Unpaid" : PaidAmount >= TotalAmount ? "Paid" : "Partial";
}
