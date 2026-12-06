using Finnova.Models.Contracts.DebtCollectorMaster;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.CollectorMaster.Rules;
using Microsoft.Extensions.Options;

namespace Finnova.Service.CollectorMaster;

/// <summary>Reference and rule checks shared by create and update (R1, R2, R3).</summary>
public sealed class CollectorChecks(
    IDebtCollectorMasterRepository repository,
    ILineOfBusinessReferencePort lobPort,
    IBranchReferencePort branchPort,
    IOptions<DebtCollectorMasterOptions> options)
{
    public sealed record Resolved(EntityMaster Entity, string Name, Guid? UserId);

    public async Task<Resolved> EnsureAsync(
        DebtCollectorType type, Guid entityId, Guid? userId, string? name, string? address,
        Guid? lob, Guid? branch, Guid? nextLevel, Guid? superLevel,
        IReadOnlyList<DebtCollectorTargetDto> targets, Guid? excludeCollectorId, CancellationToken ct)
    {
        var errors = new List<string>();

        var entity = await repository.GetEntityAsync(entityId, ct);
        if (entity is null || !entity.IsActive)
            throw new DebtCollectorMasterValidationException("Debt Collector (Entity Master) was not found or is inactive.");

        string finalName;
        Guid? finalUser = null;
        if (type == DebtCollectorType.Employee)
        {
            if (userId is null) throw new DebtCollectorMasterValidationException("Employee is required for an Employee collector.");
            var user = await repository.GetUserAsync(userId.Value, ct);
            if (user is null || !user.IsActive)
                throw new DebtCollectorMasterValidationException("Employee was not found or is inactive.");
            if (await repository.UserIsCollectorAsync(user.Id, excludeCollectorId, ct))
                throw new DebtCollectorMasterConflictException("This employee is already a Debt Collector.");
            finalName = user.Name;
            finalUser = user.Id;
        }
        else
        {
            if (userId is not null) errors.Add("A third-party collector must not have an employee.");
            if (string.IsNullOrWhiteSpace(name)) errors.Add("Name is required for a third-party collector.");
            else if (name.Trim().Length > 100) errors.Add("Name must not exceed 100 characters.");
            if (string.IsNullOrWhiteSpace(address)) errors.Add("Address is required for a third-party collector.");
            else if (address.Trim().Length > 200) errors.Add("Address must not exceed 200 characters.");
            finalName = name?.Trim() ?? string.Empty;
        }

        var scopeError = DebtCollectorMasterRules.ValidateScope(options.Value.ScopeMode, lob, branch);
        if (scopeError is not null) errors.Add(scopeError);
        if (lob is { } l && !await lobPort.ExistsActiveAsync(l, ct)) errors.Add("Line of Business was not found or is inactive.");
        if (branch is { } b && !await branchPort.ExistsActiveAsync(b, ct)) errors.Add("Branch was not found or is inactive.");

        if (nextLevel is not null && nextLevel == superLevel) errors.Add("Next Level and Super Level must be different employees.");
        foreach (var (label, id) in new[] { ("Next Level", nextLevel), ("Super Level", superLevel) })
        {
            if (id is null) continue;
            if (id == finalUser) errors.Add($"{label} must not be the collector.");
            var u = await repository.GetUserAsync(id.Value, ct);
            if (u is null || !u.IsActive) errors.Add($"{label} employee was not found or is inactive.");
        }

        errors.AddRange(DebtCollectorMasterRules.ValidateTargets(targets, lob));
        if (errors.Count > 0) throw new DebtCollectorMasterValidationException(string.Join(" ", errors));

        return new Resolved(entity, finalName, finalUser);
    }

    public static List<DebtCollectorTarget> ToTargets(IEnumerable<DebtCollectorTargetDto> rows) =>
        rows.OrderBy(r => r.Period).ThenBy(r => r.LineOfBusinessId).Select(r => new DebtCollectorTarget
        {
            Period = r.Period, LineOfBusinessId = r.LineOfBusinessId, TargetAmount = r.TargetAmount,
            CommissionPercent = r.CommissionPercent, SpecialCommissionPercent = r.SpecialCommissionPercent,
        }).ToList();
}
