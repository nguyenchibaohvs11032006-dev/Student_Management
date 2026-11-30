using System.ComponentModel.DataAnnotations;
using Student_Management.Models;

namespace Student_Management.ViewModels;

public class TuitionIndexViewModel
{
    public string? Search { get; set; }
    public string? TermName { get; set; }
    public string? Status { get; set; }
    public IList<TuitionInvoice> Invoices { get; set; } = new List<TuitionInvoice>();
    public decimal TotalAmount => Invoices.Sum(invoice => invoice.TotalAmount);
    public decimal PaidAmount => Invoices.Sum(invoice => invoice.PaidAmount);
    public decimal RemainingAmount => Math.Max(0, TotalAmount - PaidAmount);
}

public class TuitionCreateViewModel
{
    [Required]
    [Display(Name = "Student")]
    public int StudentId { get; set; }

    [Required, StringLength(100)]
    [Display(Name = "Term")]
    public string TermName { get; set; } = string.Empty;

    [Range(0, 1000000000000)]
    [Display(Name = "Total amount")]
    public decimal TotalAmount { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Due date")]
    public DateTime? DueDate { get; set; }

    [StringLength(500)]
    public string? Note { get; set; }

    [Range(0, 1000000000000)]
    [Display(Name = "Price per credit")]
    public decimal PricePerCredit { get; set; }

    public IList<Student> Students { get; set; } = new List<Student>();
    public decimal SuggestedAmount { get; set; }
    public IList<TuitionCourseItemViewModel> Courses { get; set; } = new List<TuitionCourseItemViewModel>();
}

public class TuitionCourseItemViewModel
{
    public int CourseId { get; set; }
    public string CourseCode { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public int Credits { get; set; }
}

public class TuitionPaymentViewModel
{
    public int InvoiceId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string TermName { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingAmount { get; set; }

    [Range(0.01, 1000000000000)]
    [Display(Name = "Payment amount")]
    public decimal Amount { get; set; }

    [Required, StringLength(50)]
    [Display(Name = "Payment method")]
    public string PaymentMethod { get; set; } = "Cash";

    [StringLength(500)]
    public string? Note { get; set; }
}
