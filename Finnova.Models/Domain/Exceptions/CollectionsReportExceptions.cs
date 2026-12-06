namespace Finnova.Models.Domain.Exceptions;

/// <summary>Maps to ERR-CRP-400.</summary>
public class CollectionsReportValidationException(string message) : Exception(message);

/// <summary>Maps to ERR-CRP-404.</summary>
public class CollectionsReportNotFoundException(string message) : Exception(message);

/// <summary>Maps to ERR-CRP-409.</summary>
public class CollectionsReportConflictException(string message) : Exception(message);
