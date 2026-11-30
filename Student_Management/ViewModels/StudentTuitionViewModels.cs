using System.ComponentModel.DataAnnotations;
using Student_Management.Models;

namespace Student_Management.ViewModels;

public class StudentTuitionIndexViewModel
{
    public string? Status { get; set; }
    public IList<TuitionInvoice> Invoices { get; set; } = new List<TuitionInvoice>();
    public decimal TotalAmount => Invoices.Sum(item => item.TotalAmount);
    public decimal PaidAmount => Invoices.Sum(item => item.PaidAmount);
    public decimal RemainingAmount => Math.Max(0, TotalAmount - PaidAmount);
}

public class StudentTuitionPaymentViewModel
{
    public int InvoiceId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string TermName { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingAmount { get; set; }

    [Range(0.01, 1000000000000, ErrorMessage = "Payment amount must be greater than zero.")]
    [Display(Name = "Payment amount")]
    public decimal Amount { get; set; }

    [Required, StringLength(50)]
    [Display(Name = "Payment method")]
    public string PaymentMethod { get; set; } = "Bank transfer";

    [StringLength(500)]
    public string? Note { get; set; }
}
