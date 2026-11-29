namespace Finnova.Models.Domain.Exceptions;

public abstract class ChallanRuleSetException : Exception
{
    protected ChallanRuleSetException(string message, string code) : base(message) => Code = code;
    public string Code { get; }
}

public sealed class ChallanRuleSetValidationException(string message)
    : ChallanRuleSetException(message, "ERR-CRS-400");

public sealed class ChallanRuleSetNotFoundException(string message)
    : ChallanRuleSetException(message, "ERR-CRS-404");

public sealed class ChallanRuleSetConflictException(string message)
    : ChallanRuleSetException(message, "ERR-CRS-409");

public sealed class ChallanRuleSetConcurrencyException(string message)
    : ChallanRuleSetException(message, "ERR-CRS-412");

public sealed class ChallanRuleSetConfigurationException(string message)
    : ChallanRuleSetException(message, "ERR-CRS-422");

public sealed class ChallanRuleSetDependencyException(string message)
    : ChallanRuleSetException(message, "ERR-CRS-503");