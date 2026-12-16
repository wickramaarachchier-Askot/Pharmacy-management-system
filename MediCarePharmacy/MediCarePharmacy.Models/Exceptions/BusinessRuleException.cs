namespace MediCarePharmacy.Models.Exceptions;

/// <summary>
/// Thrown when an operation breaks a business rule (insufficient stock, expired batch,
/// duplicate code, record in use...). The message is safe to show to end users.
/// </summary>
public class BusinessRuleException : Exception
{
    public BusinessRuleException(string message) : base(message) { }

    public BusinessRuleException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>Thrown when submitted data fails validation. Contains field-level errors.</summary>
public class ValidationFailedException : BusinessRuleException
{
    public IReadOnlyDictionary<string, string> Errors { get; }

    public ValidationFailedException(IReadOnlyDictionary<string, string> errors)
        : base(errors.Count == 0 ? "Validation failed." : string.Join(Environment.NewLine, errors.Values))
    {
        Errors = errors;
    }
}
