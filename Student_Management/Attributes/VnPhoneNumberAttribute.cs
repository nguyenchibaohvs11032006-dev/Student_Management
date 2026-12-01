using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace Student_Management.Attributes;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter, AllowMultiple = false)]
public sealed class VnPhoneNumberAttribute : ValidationAttribute
{
    private static readonly Regex PhoneRegex = new(@"^0\d{9}$", RegexOptions.CultureInvariant);

    public VnPhoneNumberAttribute()
        : base("Số điện thoại phải gồm đúng 10 chữ số và bắt đầu bằng số 0.")
    {
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is null || string.IsNullOrWhiteSpace(value.ToString()))
        {
            return ValidationResult.Success;
        }

        return PhoneRegex.IsMatch(value.ToString()!.Trim())
            ? ValidationResult.Success
            : new ValidationResult(ErrorMessage, new[] { validationContext.MemberName! });
    }
}
