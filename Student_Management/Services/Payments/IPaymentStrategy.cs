using Student_Management.Models;

namespace Student_Management.Services.Payments;

public interface IPaymentStrategy
{
    string PaymentMethod { get; }

    Task<PaymentStrategyResult> ProcessAsync(
        TuitionInvoice invoice,
        decimal amount,
        string? note,
        CancellationToken cancellationToken = default);
}

public sealed record PaymentStrategyResult(
    bool IsValid,
    string? ErrorMessage = null,
    string? NormalizedNote = null)
{
    public static PaymentStrategyResult Success(string? normalizedNote = null) => new(true, null, normalizedNote);

    public static PaymentStrategyResult Failure(string message) => new(false, message);
}

public sealed record PaymentProcessingResult(
    bool IsSuccessful,
    TuitionPayment? Payment = null,
    string? ErrorMessage = null)
{
    public static PaymentProcessingResult Success(TuitionPayment payment) => new(true, payment);

    public static PaymentProcessingResult Failure(string message) => new(false, null, message);
}
