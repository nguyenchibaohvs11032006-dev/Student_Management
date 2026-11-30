using System.ComponentModel.DataAnnotations;

namespace Student_Management.Models;

public class TuitionPayment
{
    public int Id { get; set; }

    [Required]
    public int InvoiceId { get; set; }
    public TuitionInvoice? Invoice { get; set; }

    [Range(0.01, 1000000000000)]
    public decimal Amount { get; set; }

    public DateTime PaidAt { get; set; } = DateTime.UtcNow;

    [Required, StringLength(50)]
    public string PaymentMethod { get; set; } = "Cash";

    [StringLength(500)]
    public string? Note { get; set; }
}
