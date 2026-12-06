namespace Finnova.Models.Domain.Exceptions;

/// <summary>Maps to ERR-DCD-400.</summary>
public class DebtCollectorDiaryValidationException(string message) : Exception(message);

/// <summary>Maps to ERR-DCD-404. Also used for a confidential remark the caller may not see.</summary>
public class DebtCollectorDiaryNotFoundException(string message) : Exception(message);

/// <summary>Maps to ERR-DCD-409.</summary>
public class DebtCollectorDiaryConflictException(string message) : Exception(message);

/// <summary>Maps to ERR-DCD-403 (the caller is not allowed to act on the account or remark).</summary>
public class DebtCollectorDiaryForbiddenException(string message) : Exception(message);

/// <summary>Maps to ERR-DCD-503 (Document Number Control has no usable scheme for the diary number).</summary>
public class DebtCollectorDiaryNumberingException(string message) : Exception(message);

/// <summary>Maps to ERR-DCD-503 (the image storage is not configured or failed).</summary>
public class DebtCollectorDiaryStorageException(string message, Exception? inner = null) : Exception(message, inner);
