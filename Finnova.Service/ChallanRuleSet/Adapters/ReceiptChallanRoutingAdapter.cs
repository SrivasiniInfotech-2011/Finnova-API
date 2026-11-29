using Finnova.Models.Contracts.ChallanRuleSets;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Context;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Service.ChallanRuleSet.Adapters;

public interface IReceiptPostingStateReader
{
    Task<bool> IsPostedAsync(Guid receiptId, CancellationToken cancellationToken);
}

public interface IReceiptChallanRoutingAdapter
{
    Task<ChallanRoutingSnapshot> ResolveAndPersistSnapshotAsync(Guid receiptId, ChallanRoutingResolveRequest request, CancellationToken cancellationToken = default);
    Task EnsureSnapshotBeforePostingAsync(Guid receiptId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Resolves routing before a ChallanReceipt is created and verifies the durable snapshot
/// after the generation transaction commits. The request-scoped dictionary was deliberately
/// removed because recovery runs in a different request scope.
/// </summary>
public sealed class ReceiptChallanRoutingAdapter(
    IChallanRoutingResolver resolver,
    FinnovaDbContext db,
    IReceiptPostingStateReader postingState) : IReceiptChallanRoutingAdapter
{
    public async Task<ChallanRoutingSnapshot> ResolveAndPersistSnapshotAsync(Guid receiptId, ChallanRoutingResolveRequest request, CancellationToken cancellationToken = default)
    {
        if (await postingState.IsPostedAsync(receiptId, cancellationToken))
            throw new ChallanRuleSetConfigurationException("Posted records are not re-resolved by Challan Rule Engine.");

        // The caller assigns this returned value to ChallanReceipt.RoutingSnapshot in the
        // same generation transaction. That entity is the durable snapshot owner.
        return await resolver.ResolveAsync(request, cancellationToken);
    }

    public async Task EnsureSnapshotBeforePostingAsync(Guid receiptId, CancellationToken cancellationToken = default)
    {
        var exists = await db.ChallanReceipts.AsNoTracking()
            .AnyAsync(x => x.ReceiptId == receiptId && x.RoutingSnapshot != null, cancellationToken);
        if (!exists)
            throw new ChallanRuleSetConfigurationException("Challan routing must be resolved before JV submission.");
    }
}

public sealed class ReceiptPostingStateReader(FinnovaDbContext db) : IReceiptPostingStateReader
{
    public Task<bool> IsPostedAsync(Guid receiptId, CancellationToken cancellationToken)
        => db.Receipts.AsNoTracking().Where(x => x.Id == receiptId).Select(x => x.PostingStatus != Finnova.Models.Domain.Enums.PostingStatus.NotSubmitted).SingleOrDefaultAsync(cancellationToken);
}
