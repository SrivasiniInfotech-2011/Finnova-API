using Finnova.Models.Domain.Entities;

namespace Finnova.Repository.Interfaces;

public interface IDraweeBankRepository : IRepository<DraweeBank>
{
    /// <summary>Search + page (R8). Term filters BankCode OR BankName (substring, case-insensitive);
    /// null/blank term = no filter. Ordered by BankName asc then BankCode asc (R8.10). Returns page
    /// + total. Includes owned branches/restriction for the page items.</summary>
    Task<(List<DraweeBank> Items, int Total)> GetPagedAsync(
        string? searchTerm, int page, int pageSize, CancellationToken ct = default);

    /// <summary>Load the bank aggregate (bank + branches + restriction) by id, or null if absent
    /// (R5, R6.7).</summary>
    Task<DraweeBank?> GetAggregateByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Case-insensitive, trimmed uniqueness check on BankCode (R2). excludeId supports
    /// self-exclusion on update (R2.4).</summary>
    Task<bool> ExistsByBankCodeAsync(string bankCode, Guid? excludeId = null, CancellationToken ct = default);

}
