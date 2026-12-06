namespace Finnova.Models.Domain.Exceptions;

/// <summary>No aging bucket configuration exists yet. Maps to ERR-AGB-404.</summary>
public class AgingBucketNotConfiguredException : Exception
{
    public AgingBucketNotConfiguredException()
        : base("Aging bucket parameters have not been configured.") { }
}

/// <summary>Requested version does not exist. Maps to ERR-AGB-404.</summary>
public class AgingBucketVersionNotFoundException : Exception
{
    public AgingBucketVersionNotFoundException(int version)
        : base($"Aging bucket version {version} was not found.") { }
}

/// <summary>The Current version changed since the caller loaded it. Maps to ERR-AGB-409.</summary>
public class AgingBucketConcurrencyException : Exception
{
    public AgingBucketConcurrencyException()
        : base("The aging bucket configuration was changed by another user. Reload and try again.") { }
}
