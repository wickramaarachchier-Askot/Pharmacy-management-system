using System.Text.RegularExpressions;
using MediCarePharmacy.Models.Exceptions;

namespace MediCarePharmacy.Business.Validators;

/// <summary>Collects field-level errors keyed by property name (bound to the matching form field).</summary>
public sealed class ValidationResult
{
    private readonly Dictionary<string, string> _errors = new();

    public IReadOnlyDictionary<string, string> Errors => _errors;
    public bool IsValid => _errors.Count == 0;

    public void Add(string property, string message)
    {
        if (!_errors.ContainsKey(property))
            _errors[property] = message;
    }

    public ValidationResult Required(string property, string? value, string label, int maxLength = 0)
    {
        if (string.IsNullOrWhiteSpace(value))
            Add(property, $"{label} is required.");
        else if (maxLength > 0 && value.Trim().Length > maxLength)
            Add(property, $"{label} cannot exceed {maxLength} characters.");
        return this;
    }

    public ValidationResult MaxLength(string property, string? value, string label, int maxLength)
    {
        if (!string.IsNullOrEmpty(value) && value.Trim().Length > maxLength)
            Add(property, $"{label} cannot exceed {maxLength} characters.");
        return this;
    }

    public ValidationResult NonNegative(string property, decimal value, string label)
    {
        if (value < 0) Add(property, $"{label} cannot be negative.");
        return this;
    }

    public ValidationResult NonNegative(string property, int value, string label)
    {
        if (value < 0) Add(property, $"{label} cannot be negative.");
        return this;
    }

    public ValidationResult Positive(string property, int value, string label)
    {
        if (value <= 0) Add(property, $"{label} must be a positive whole number.");
        return this;
    }

    public ValidationResult Email(string property, string? value, bool required = false)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            if (required) Add(property, "Email is required.");
        }
        else if (!ValidationRules.IsValidEmail(value))
        {
            Add(property, "Enter a valid email address (e.g. name@example.com).");
        }
        return this;
    }

    public ValidationResult Phone(string property, string? value, bool required = true)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            if (required) Add(property, "Phone number is required.");
        }
        else if (!ValidationRules.IsValidPhone(value))
        {
            Add(property, "Enter a valid Sri Lankan phone number (e.g. 0771234567 or +94771234567).");
        }
        return this;
    }

    /// <summary>Throws a ValidationFailedException when any rule failed.</summary>
    public void ThrowIfInvalid()
    {
        if (!IsValid) throw new ValidationFailedException(new Dictionary<string, string>(_errors));
    }
}

public static partial class ValidationRules
{
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]{2,}$", RegexOptions.IgnoreCase)]
    private static partial Regex EmailRegex();

    // Sri Lankan numbers: 10 digits starting with 0, or +94 followed by 9 digits.
    [GeneratedRegex(@"^(?:\+94|0)\d{9}$")]
    private static partial Regex PhoneRegex();

    [GeneratedRegex(@"^[A-Z0-9][A-Z0-9\-]{2,19}$")]
    private static partial Regex CodeRegex();

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9\-/\.]{0,49}$")]
    private static partial Regex BatchRegex();

    [GeneratedRegex(@"^[A-Za-z0-9._]{3,50}$")]
    private static partial Regex UsernameRegex();

    public static bool IsValidEmail(string value) => value.Trim().Length <= 100 && EmailRegex().IsMatch(value.Trim());

    public static string NormalizePhone(string value) => value.Replace(" ", "").Replace("-", "").Trim();

    public static bool IsValidPhone(string value) => PhoneRegex().IsMatch(NormalizePhone(value));

    public static bool IsValidCode(string value) => CodeRegex().IsMatch(value.Trim().ToUpperInvariant());

    public static bool IsValidBatchNumber(string value) => BatchRegex().IsMatch(value.Trim());

    public static bool IsValidUsername(string value) => UsernameRegex().IsMatch(value.Trim());

    /// <summary>Password policy: at least 8 characters with upper-case, lower-case letters and a digit.</summary>
    public static string? CheckPasswordPolicy(string? password)
    {
        if (string.IsNullOrEmpty(password)) return "Password is required.";
        if (password.Length < 8) return "Password must be at least 8 characters long.";
        if (password.Length > 128) return "Password cannot exceed 128 characters.";
        if (!password.Any(char.IsUpper)) return "Password must contain an upper-case letter.";
        if (!password.Any(char.IsLower)) return "Password must contain a lower-case letter.";
        if (!password.Any(char.IsDigit)) return "Password must contain a digit.";
        return null;
    }
}
