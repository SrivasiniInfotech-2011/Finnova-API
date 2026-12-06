namespace Finnova.Models.Domain.Exceptions;

/// <summary>Maps to ERR-DCT-400.</summary>
public class DueTransferValidationException(string message) : Exception(message);

/// <summary>Maps to ERR-DCT-404.</summary>
public class DueTransferNotFoundException(string message) : Exception(message);

/// <summary>Maps to ERR-DCT-409.</summary>
public class DueTransferConflictException(string message) : Exception(message);
