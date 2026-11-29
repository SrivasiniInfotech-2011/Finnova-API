using Finnova.Models.Contracts.ChallanRuleSets;
using Finnova.Repository.Context;
using Finnova.Service.ChallanRuleSet.Ports;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Service.ChallanRuleSet.Adapters;

public sealed class LineOfBusinessReferenceAdapter(FinnovaDbContext db) : ILineOfBusinessReference
{
    public async Task<LineOfBusinessReference?> GetAsync(Guid id, CancellationToken ct) => await db.LinesOfBusiness.AsNoTracking().Where(x => x.Id == id).Select(x => new LineOfBusinessReference(x.Id, x.LOB_Name, x.IsActive)).SingleOrDefaultAsync(ct);
}

public sealed class LocationReferenceAdapter(FinnovaDbContext db) : ILocationReference
{
    public async Task<LocationReference?> GetLevelFiveAsync(Guid id, CancellationToken ct) => await db.Locations.AsNoTracking().Where(x => x.Id == id).Select(x => new LocationReference(x.Id, x.Name, x.Level, x.IsActive)).SingleOrDefaultAsync(ct);
    public async Task<IReadOnlyList<LocationReference>> GetActiveForLineOfBusinessAsync(Guid lobId, CancellationToken ct)
    {
        var branchIds = db.Receipts.AsNoTracking().Where(x => x.LineOfBusinessId == lobId).Select(x => x.BranchId).Distinct();
        return await db.Locations.AsNoTracking().Where(x => x.IsActive && x.Level == 5 && branchIds.Contains(x.Id)).OrderBy(x => x.Name).Select(x => new LocationReference(x.Id, x.Name, x.Level, x.IsActive)).ToListAsync(ct);
    }
}

public sealed class DraweeBankReferenceAdapter(FinnovaDbContext db) : IDraweeBankReference
{
    public async Task<DraweeBankReference?> GetByCodeAsync(string normalizedCode, CancellationToken ct) => await db.DraweeBanks.AsNoTracking().Where(x => x.BankCode == normalizedCode).Select(x => new DraweeBankReference(x.Id, x.BankCode, x.IsActive)).SingleOrDefaultAsync(ct);
}

public sealed class DepositBankAccountReferenceAdapter(FinnovaDbContext db) : IDepositBankAccountReference
{
    public async Task<IReadOnlyList<DepositBankAccountReference>> GetActiveByCodeAsync(string depositBankCode, Guid branchId, CancellationToken ct)
    {
        var branchName = await db.Locations.AsNoTracking().Where(x => x.Id == branchId && x.IsActive && x.Level == 5).Select(x => x.Name).SingleOrDefaultAsync(ct);
        if (branchName is null) return Array.Empty<DepositBankAccountReference>();
        var code = depositBankCode.Trim().ToUpperInvariant();
        var exactBankNames = new[] { code, $"{code} BANK" };
        return await db.FaBankAccounts.AsNoTracking()
            .Where(x => x.IsActive && x.BankBranch == branchName && exactBankNames.Contains(x.BankName.ToUpper()))
            .OrderBy(x => x.Id)
            .Select(x => new DepositBankAccountReference(x.Id, code, x.BankName, x.AccountNumber, x.BankBranch, x.MicrCode, x.GlCode, x.SlCode, x.IsActive)).ToListAsync(ct);
    }
}

public interface IChallanRuleSetLookupService
{
    Task<IReadOnlyList<LineOfBusinessOption>> GetLinesOfBusinessAsync(CancellationToken ct);
    Task<IReadOnlyList<LocationOption>> GetLocationsAsync(Guid lineOfBusinessId, CancellationToken ct);
    Task<IReadOnlyList<DepositBankCodeOption>> GetDepositBankCodesAsync(Guid lineOfBusinessId, Guid branchId, CancellationToken ct);
}

public sealed class ChallanRuleSetLookupService(FinnovaDbContext db) : IChallanRuleSetLookupService
{
    public async Task<IReadOnlyList<LineOfBusinessOption>> GetLinesOfBusinessAsync(CancellationToken ct) => await db.LinesOfBusiness.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.LOB_Name).Select(x => new LineOfBusinessOption(x.Id, x.LOB_Name, x.IsActive)).ToListAsync(ct);
    public async Task<IReadOnlyList<LocationOption>> GetLocationsAsync(Guid lineOfBusinessId, CancellationToken ct)
    {
        var branchIds = db.Receipts.AsNoTracking().Where(x => x.LineOfBusinessId == lineOfBusinessId).Select(x => x.BranchId).Distinct();
        return await db.Locations.AsNoTracking().Where(x => x.IsActive && x.Level == 5 && branchIds.Contains(x.Id)).OrderBy(x => x.Name).Select(x => new LocationOption(x.Id, x.Name, x.Level, x.IsActive)).ToListAsync(ct);
    }
    public async Task<IReadOnlyList<DepositBankCodeOption>> GetDepositBankCodesAsync(Guid lineOfBusinessId, Guid branchId, CancellationToken ct)
    {
        var branchName = await db.Locations.AsNoTracking().Where(x => x.Id == branchId && x.IsActive && x.Level == 5).Select(x => x.Name).SingleOrDefaultAsync(ct);
        if (branchName is null) return Array.Empty<DepositBankCodeOption>();
        var receiptIds = db.Receipts.AsNoTracking().Where(x => x.LineOfBusinessId == lineOfBusinessId && x.BranchId == branchId).Select(x => x.Id);
        var accountIds = db.ReceiptBankTransferDetails.AsNoTracking().Where(x => receiptIds.Contains(x.ReceiptId)).Select(x => x.FaBankAccountId).Distinct();
        return await db.FaBankAccounts.AsNoTracking().Where(x => x.IsActive && x.BankBranch == branchName && accountIds.Contains(x.Id)).OrderBy(x => x.BankName).Select(x => new DepositBankCodeOption(x.BankName, x.Id, x.BankName, x.AccountNumber, x.IsActive)).ToListAsync(ct);
    }
}
