namespace Finnova.Models.Domain.Exceptions;

/// <summary>Maps to ERR-DCM-400.</summary>
public class DebtCollectorMasterValidationException(string message) : Exception(message);

/// <summary>Maps to ERR-DCM-404.</summary>
public class DebtCollectorMasterNotFoundException(string message) : Exception(message);

/// <summary>Maps to ERR-DCM-409.</summary>
public class DebtCollectorMasterConflictException(string message) : Exception(message);
