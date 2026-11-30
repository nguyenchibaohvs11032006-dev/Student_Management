using Student_Management.Models;

namespace Student_Management.Tests;

public class TuitionInvoiceTests
{
    [Fact]
    public void TuitionInvoice_WithNoPayment_ReturnsUnpaidAndFullRemainingAmount()
    {
        var invoice = new TuitionInvoice { TotalAmount = 1000m, PaidAmount = 0m };

        Assert.Equal("Unpaid", invoice.Status);
        Assert.Equal(1000m, invoice.RemainingAmount);
    }

    [Fact]
    public void TuitionInvoice_WithPartialPayment_ReturnsPartialAndRemainingAmount()
    {
        var invoice = new TuitionInvoice { TotalAmount = 1000m, PaidAmount = 350m };

        Assert.Equal("Partial", invoice.Status);
        Assert.Equal(650m, invoice.RemainingAmount);
    }

    [Fact]
    public void TuitionInvoice_WhenPaidAtOrAboveTotal_ReturnsPaidAndZeroRemainingAmount()
    {
        var invoice = new TuitionInvoice { TotalAmount = 1000m, PaidAmount = 1000m };

        Assert.Equal("Paid", invoice.Status);
        Assert.Equal(0m, invoice.RemainingAmount);
    }

    [Fact]
    public void TuitionInvoice_WhenPaidAmountExceedsTotal_ClampsRemainingAmountToZero()
    {
        var invoice = new TuitionInvoice { TotalAmount = 1000m, PaidAmount = 1200m };

        Assert.Equal("Paid", invoice.Status);
        Assert.Equal(0m, invoice.RemainingAmount);
    }
}
