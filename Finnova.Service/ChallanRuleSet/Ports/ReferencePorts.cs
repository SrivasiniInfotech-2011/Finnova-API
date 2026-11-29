namespace Finnova.Service.ChallanRuleSet.Ports;

public sealed record LineOfBusinessReference(Guid Id, string Name, bool IsActive);
public sealed record LocationReference(Guid BranchId, string Name, int Level, bool IsActive);
public sealed record DraweeBankReference(Guid Id, string BankCode, bool IsActive);
public sealed record DepositBankAccountReference(
    Guid Id,
    string DepositBankCode,
    string DepositBankName,
    string AccountNumber,
    string? BranchName,
    string? MicrCode,
    string? GlCode,
    string? SlCode,
    bool IsActive);

public interface ILineOfBusinessReference
{
    Task<LineOfBusinessReference?> GetAsync(Guid id, CancellationToken cancellationToken);
}

public interface ILocationReference
{
    Task<LocationReference?> GetLevelFiveAsync(Guid branchId, CancellationToken cancellationToken);
    Task<IReadOnlyList<LocationReference>> GetActiveForLineOfBusinessAsync(Guid lobId, CancellationToken cancellationToken);
}

public interface IDraweeBankReference
{
    Task<DraweeBankReference?> GetByCodeAsync(string normalizedCode, CancellationToken cancellationToken);
}

public interface IDepositBankAccountReference
{
    Task<IReadOnlyList<DepositBankAccountReference>> GetActiveByCodeAsync(string depositBankCode, Guid branchId, CancellationToken cancellationToken);
}