namespace Finnova.Models.Domain.Exceptions;

/// <summary>
/// Thrown for drawee-bank domain validation failures surfaced outside FluentValidation
/// Maps to ERR-DRB-400 by type.
/// </summary>
public class DraweeBankValidationException : Exception
{
    public const string ErrorCode = "ERR-DRB-400";

    public DraweeBankValidationException(string message)
        : base(message)
    {
    }
}
