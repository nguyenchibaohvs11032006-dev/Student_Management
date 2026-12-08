using Student_Management.Models;

namespace Student_Management.Services.Payments;

public abstract class PaymentStrategyBase : IPaymentStrategy
{
    public abstract string PaymentMethod { get; }

    public virtual Task<PaymentStrategyResult> ProcessAsync(
        TuitionInvoice invoice,
        decimal amount,
        string? note,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(PaymentStrategyResult.Success(Normalize(note)));
    }

    protected static PaymentStrategyResult RequireNote(string? note, string errorMessage)
    {
        return string.IsNullOrWhiteSpace(note)
            ? PaymentStrategyResult.Failure(errorMessage)
            : PaymentStrategyResult.Success(note.Trim());
    }

    protected static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed class CashPaymentStrategy : PaymentStrategyBase
{
    public override string PaymentMethod => "Cash";

    public override Task<PaymentStrategyResult> ProcessAsync(
        TuitionInvoice invoice,
        decimal amount,
        string? note,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(PaymentStrategyResult.Success(
            string.IsNullOrWhiteSpace(note) ? "Cash payment" : note.Trim()));
    }
}

public sealed class BankTransferPaymentStrategy : PaymentStrategyBase
{
    public override string PaymentMethod => "Bank transfer";

    public override Task<PaymentStrategyResult> ProcessAsync(
        TuitionInvoice invoice,
        decimal amount,
        string? note,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(RequireNote(
            note,
            "Please provide the bank transfer reference in the note."));
    }
}

public sealed class CardPaymentStrategy : PaymentStrategyBase
{
    public override string PaymentMethod => "Card";

    public override Task<PaymentStrategyResult> ProcessAsync(
        TuitionInvoice invoice,
        decimal amount,
        string? note,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(PaymentStrategyResult.Success(Normalize(note)));
    }
}

public sealed class OtherPaymentStrategy : PaymentStrategyBase
{
    public override string PaymentMethod => "Other";

    public override Task<PaymentStrategyResult> ProcessAsync(
        TuitionInvoice invoice,
        decimal amount,
        string? note,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(RequireNote(
            note,
            "Please describe the other payment method in the note."));
    }
}
