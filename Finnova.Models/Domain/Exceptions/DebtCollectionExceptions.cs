namespace Finnova.Models.Domain.Exceptions;

/// <summary>Maps to ERR-DCA-400.</summary>
public class DebtCollectionValidationException(string message) : Exception(message);

/// <summary>Maps to ERR-DCA-404.</summary>
public class DebtCollectionNotFoundException(string message) : Exception(message);

/// <summary>Maps to ERR-DCA-409.</summary>
public class DebtCollectionConflictException(string message) : Exception(message);
