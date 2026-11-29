using Finnova.Models.Contracts.ChallanProcessing;
using Finnova.Repository.Context;
using Finnova.Service.ChallanProcessing.Ports;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Service.ChallanProcessing.Adapters;

public sealed class ChallanLookupReader(FinnovaDbContext db) : IChallanLookupReader
{
    public async Task<IReadOnlyList<LookupOption>> GetLinesOfBusinessAsync(CancellationToken ct)
        => await db.LinesOfBusiness.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.LOB_Name)
            .Select(x => new LookupOption(x.Id, x.LOB_Name)).ToListAsync(ct);

    public async Task<IReadOnlyList<LookupOption>> GetBranchesAsync(Guid lineOfBusinessId, CancellationToken ct)
    {
        var branchIds = db.Receipts.AsNoTracking().Where(x => x.LineOfBusinessId == lineOfBusinessId && !x.IsCancelled && !x.IsBounced)
            .Select(x => x.BranchId).Distinct();
        return await db.Locations.AsNoTracking().Where(x => x.IsActive && x.Level == 5 && branchIds.Contains(x.Id))
            .OrderBy(x => x.Name).Select(x => new LookupOption(x.Id, x.Name)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<LookupOption>> GetDepositBanksAsync(Guid lineOfBusinessId, Guid branchId, CancellationToken ct)
    {
        var branchName = await db.Locations.AsNoTracking().Where(x => x.Id == branchId && x.IsActive && x.Level == 5)
            .Select(x => x.Name).SingleOrDefaultAsync(ct);
        if (branchName is null) return Array.Empty<LookupOption>();
        var receiptIds = db.Receipts.AsNoTracking().Where(x => x.LineOfBusinessId == lineOfBusinessId && x.BranchId == branchId).Select(x => x.Id);
        var accountIds = db.ReceiptBankTransferDetails.AsNoTracking().Where(x => receiptIds.Contains(x.ReceiptId)).Select(x => x.FaBankAccountId).Distinct();
        return await db.FaBankAccounts.AsNoTracking().Where(x => x.IsActive && x.BankBranch == branchName && accountIds.Contains(x.Id))
            .OrderBy(x => x.BankName).Select(x => new LookupOption(x.Id, x.BankName)).ToListAsync(ct);
    }
}
