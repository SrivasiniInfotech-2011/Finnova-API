using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;

namespace Finnova.Service.DebtCollection;

/// <summary>Reference checks shared by rule create and update (R1.2 to R1.4, Region).</summary>
public sealed class AllocationRuleGuard(
    IDebtCollectionRepository repository,
    IAgingBucketRepository agingRepository,
    ILineOfBusinessReferencePort lobPort,
    IBranchReferencePort branchPort,
    ILocationRegionPort? regions = null)
{
    public sealed record Checked(DebtCollectorMaster Collector, Guid? LineOfBusinessId, Guid? BranchId);

    /// <summary>Returns the collector and the rule's effective LOB and Branch (blank values come from the collector).</summary>
    public async Task<Checked> EnsureValidAsync(
        Guid collectorId, string daySlabCode, Guid? lineOfBusinessId, Guid? branchId, Guid? regionId, CancellationToken ct)
    {
        var collector = await repository.GetCollectorAsync(collectorId, ct);
        if (collector is null || !collector.IsActive)
            throw new DebtCollectionValidationException("Debt Collector was not found or is inactive.");

        if (lineOfBusinessId is { } l && collector.LineOfBusinessId is { } cl && l != cl)
            throw new DebtCollectionValidationException("The rule's Line of Business conflicts with the collector's Line of Business.");
        if (branchId is { } b && collector.BranchId is { } cb && b != cb)
            throw new DebtCollectionValidationException("The rule's Branch conflicts with the collector's Branch.");
        var lob = lineOfBusinessId ?? collector.LineOfBusinessId;
        var branch = branchId ?? collector.BranchId;

        var configs = await agingRepository.GetAllCurrentAsync(ct);
        if (configs.Count == 0)
            throw new DebtCollectionConflictException("Aging buckets are not configured. Publish an Aging Bucket configuration first.");
        if (!configs.SelectMany(c => c.DaySlabs).Any(d => d.Code == daySlabCode))
            throw new DebtCollectionValidationException($"Day slab '{daySlabCode}' does not exist in the current Aging Bucket configuration.");

        if (lob is { } lobId && !await lobPort.ExistsActiveAsync(lobId, ct))
            throw new DebtCollectionValidationException("Line of Business was not found or is inactive.");
        if (branch is { } branchGuid && !await branchPort.ExistsActiveAsync(branchGuid, ct))
            throw new DebtCollectionValidationException("Branch was not found or is inactive.");

        if (regionId is { } region)
        {
            if (regions is null || !await regions.RegionExistsAsync(region, ct))
                throw new DebtCollectionValidationException("Region was not found or is inactive.");
            if (branch is { } br)
            {
                var map = await regions.GetBranchRegionMapAsync(ct);
                if (!map.TryGetValue(br, out var actual) || actual != region)
                    throw new DebtCollectionValidationException("The Branch is not in the selected Region.");
            }
        }

        return new Checked(collector, lob, branch);
    }
}
