using FluentValidation;
using Finnova.Models.Contracts.DebtCollection;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.Mappers;
using MediatR;

namespace Finnova.Service.DebtCollection.Commands;

// ---------- Create ----------
public sealed record CreateAllocationRuleCommand(
    string Code, Guid DebtCollectorId, string DaySlabCode, ValueSeverity? Severity,
        Guid? LineOfBusinessId, Guid? BranchId, int? Priority, int? MaxActiveAccounts, bool? IsActive,
        string ActingUser, Guid? RegionId = null) : IRequest<AllocationRuleResponse>;

public class CreateAllocationRuleCommandValidator : AbstractValidator<CreateAllocationRuleCommand>
{
    public CreateAllocationRuleCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("Rule code is required.")
            .MaximumLength(30).WithMessage("Rule code must not exceed 30 characters.");
        RuleFor(x => x.DebtCollectorId).NotEmpty().WithMessage("Debt Collector is required.");
        RuleFor(x => x.DaySlabCode).NotEmpty().WithMessage("Day slab is required.")
            .MaximumLength(20).WithMessage("Day slab code must not exceed 20 characters.");
        RuleFor(x => x.Severity).IsInEnum().When(x => x.Severity.HasValue).WithMessage("Severity is invalid.");
        RuleFor(x => x.Priority).InclusiveBetween(1, 9999).When(x => x.Priority.HasValue)
            .WithMessage("Priority must be from 1 to 9999.");
        RuleFor(x => x.MaxActiveAccounts).GreaterThanOrEqualTo(1).When(x => x.MaxActiveAccounts.HasValue)
            .WithMessage("Maximum active accounts must be 1 or more.");
        RuleFor(x => x.ActingUser).NotEmpty();
    }
}

public class CreateAllocationRuleCommandHandler(IDebtCollectionRepository repository, AllocationRuleGuard guard)
    : IRequestHandler<CreateAllocationRuleCommand, AllocationRuleResponse>
{
    public async Task<AllocationRuleResponse> Handle(CreateAllocationRuleCommand request, CancellationToken ct)
    {
        var code = request.Code.Trim();
        var slab = request.DaySlabCode.Trim();
        var checkedRule = await guard.EnsureValidAsync(
            request.DebtCollectorId, slab, request.LineOfBusinessId, request.BranchId, request.RegionId, ct);
        var collector = checkedRule.Collector;

        if (await repository.RuleCodeExistsAsync(code, null, ct))
            throw new DebtCollectionConflictException("Rule code must be unique.");
        if (await repository.RuleCriteriaExistsAsync(
                request.DebtCollectorId, slab, request.Severity, checkedRule.LineOfBusinessId, checkedRule.BranchId,
                request.RegionId, null, ct))
            throw new DebtCollectionConflictException("An identical rule already exists for this Debt Collector.");

        var now = DateTime.UtcNow;
        var rule = new DebtCollectorAllocationRule
        {
            Code = code, DebtCollectorId = request.DebtCollectorId, DaySlabCode = slab,
            Severity = request.Severity, LineOfBusinessId = checkedRule.LineOfBusinessId, BranchId = checkedRule.BranchId,
            RegionId = request.RegionId,
            Priority = request.Priority ?? 100, MaxActiveAccounts = request.MaxActiveAccounts,
            IsActive = request.IsActive ?? true, CreatedAtUtc = now, UpdatedAtUtc = now,
            CreatedBy = request.ActingUser, UpdatedBy = request.ActingUser,
        };
        await repository.AddRuleAsync(rule, ct);
        await repository.AddRuleAuditAsync(new DebtCollectorRuleAuditEntry
        {
            RuleId = rule.Id, Action = AllocationRuleAuditAction.Create, OldValues = null,
            NewValues = DebtCollectionMapper.AuditSnapshot(rule),
            Summary = $"Created rule '{rule.Code}'.", ChangedBy = request.ActingUser, ChangedAtUtc = now,
        }, ct);

        return rule.ToResponse(new Dictionary<Guid, DebtCollectorMaster> { [collector.Id] = collector });
    }
}

// ---------- Update ----------
public sealed record UpdateAllocationRuleCommand(
    Guid Id, Guid DebtCollectorId, string DaySlabCode, ValueSeverity? Severity,
        Guid? LineOfBusinessId, Guid? BranchId, int Priority, int? MaxActiveAccounts, bool IsActive,
        string ActingUser, Guid? RegionId = null) : IRequest<AllocationRuleResponse>;

public class UpdateAllocationRuleCommandValidator : AbstractValidator<UpdateAllocationRuleCommand>
{
    public UpdateAllocationRuleCommandValidator()
    {
        RuleFor(x => x.DebtCollectorId).NotEmpty().WithMessage("Debt Collector is required.");
        RuleFor(x => x.DaySlabCode).NotEmpty().WithMessage("Day slab is required.")
            .MaximumLength(20).WithMessage("Day slab code must not exceed 20 characters.");
        RuleFor(x => x.Severity).IsInEnum().When(x => x.Severity.HasValue).WithMessage("Severity is invalid.");
        RuleFor(x => x.Priority).InclusiveBetween(1, 9999).WithMessage("Priority must be from 1 to 9999.");
        RuleFor(x => x.MaxActiveAccounts).GreaterThanOrEqualTo(1).When(x => x.MaxActiveAccounts.HasValue)
            .WithMessage("Maximum active accounts must be 1 or more.");
        RuleFor(x => x.ActingUser).NotEmpty();
    }
}

public class UpdateAllocationRuleCommandHandler(IDebtCollectionRepository repository, AllocationRuleGuard guard)
    : IRequestHandler<UpdateAllocationRuleCommand, AllocationRuleResponse>
{
    public async Task<AllocationRuleResponse> Handle(UpdateAllocationRuleCommand request, CancellationToken ct)
    {
        var rule = await repository.GetRuleAsync(request.Id, ct)
            ?? throw new DebtCollectionNotFoundException($"Allocation rule '{request.Id}' was not found.");
        var slab = request.DaySlabCode.Trim();
        var checkedRule = await guard.EnsureValidAsync(
            request.DebtCollectorId, slab, request.LineOfBusinessId, request.BranchId, request.RegionId, ct);
        var collector = checkedRule.Collector;

        if (await repository.RuleCriteriaExistsAsync(
                request.DebtCollectorId, slab, request.Severity, checkedRule.LineOfBusinessId, checkedRule.BranchId,
                request.RegionId, rule.Id, ct))
            throw new DebtCollectionConflictException("An identical rule already exists for this Debt Collector.");

        var before = DebtCollectionMapper.AuditSnapshot(rule);
        rule.DebtCollectorId = request.DebtCollectorId;
        rule.DaySlabCode = slab;
        rule.Severity = request.Severity;
        rule.LineOfBusinessId = checkedRule.LineOfBusinessId;
        rule.BranchId = checkedRule.BranchId;
        rule.RegionId = request.RegionId;
        rule.Priority = request.Priority;
        rule.MaxActiveAccounts = request.MaxActiveAccounts;
        rule.IsActive = request.IsActive;
        rule.UpdatedAtUtc = DateTime.UtcNow;
        rule.UpdatedBy = request.ActingUser;
        await repository.SaveChangesAsync(ct);

        await repository.AddRuleAuditAsync(new DebtCollectorRuleAuditEntry
        {
            RuleId = rule.Id, Action = AllocationRuleAuditAction.Update, OldValues = before,
            NewValues = DebtCollectionMapper.AuditSnapshot(rule),
            Summary = $"Updated rule '{rule.Code}'.", ChangedBy = request.ActingUser, ChangedAtUtc = rule.UpdatedAtUtc,
        }, ct);

        return rule.ToResponse(new Dictionary<Guid, DebtCollectorMaster> { [collector.Id] = collector });
    }
}

// ---------- Activate / deactivate ----------
public sealed record SetAllocationRuleActiveCommand(Guid Id, bool IsActive, string ActingUser)
    : IRequest<AllocationRuleResponse>;

public class SetAllocationRuleActiveCommandHandler(IDebtCollectionRepository repository)
    : IRequestHandler<SetAllocationRuleActiveCommand, AllocationRuleResponse>
{
    public async Task<AllocationRuleResponse> Handle(SetAllocationRuleActiveCommand request, CancellationToken ct)
    {
        var rule = await repository.GetRuleAsync(request.Id, ct)
            ?? throw new DebtCollectionNotFoundException($"Allocation rule '{request.Id}' was not found.");

        if (rule.IsActive != request.IsActive)
        {
            var before = DebtCollectionMapper.AuditSnapshot(rule);
            rule.IsActive = request.IsActive;
            rule.UpdatedAtUtc = DateTime.UtcNow;
            rule.UpdatedBy = request.ActingUser;
            await repository.SaveChangesAsync(ct);
            await repository.AddRuleAuditAsync(new DebtCollectorRuleAuditEntry
            {
                RuleId = rule.Id,
                Action = request.IsActive ? AllocationRuleAuditAction.Activate : AllocationRuleAuditAction.Deactivate,
                OldValues = before, NewValues = DebtCollectionMapper.AuditSnapshot(rule),
                Summary = $"{(request.IsActive ? "Activated" : "Deactivated")} rule '{rule.Code}'.",
                ChangedBy = request.ActingUser, ChangedAtUtc = rule.UpdatedAtUtc,
            }, ct);
        }

        var map = await repository.GetCollectorsByIdsAsync(new[] { rule.DebtCollectorId }, ct);
        return rule.ToResponse(map);
    }
}
