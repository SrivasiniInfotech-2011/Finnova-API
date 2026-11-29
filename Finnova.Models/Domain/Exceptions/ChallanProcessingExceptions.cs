namespace Finnova.Models.Domain.Exceptions;

public abstract class ChallanProcessingException(string message, string code) : Exception(message)
{
    public string Code { get; } = code;
}

public sealed class ChallanProcessingValidationException(string message) : ChallanProcessingException(message, "ERR-CHL-400");
public sealed class ChallanProcessingAuthorizationException(string message) : ChallanProcessingException(message, "ERR-CHL-403");
public sealed class ChallanProcessingNotFoundException(string message) : ChallanProcessingException(message, "ERR-CHL-404");
public sealed class ChallanProcessingConflictException(string message) : ChallanProcessingException(message, "ERR-CHL-409");
public sealed class ChallanProcessingConfigurationException(string message) : ChallanProcessingException(message, "ERR-CHL-422");
public sealed class ChallanProcessingDependencyException(string message) : ChallanProcessingException(message, "ERR-CHL-503");
