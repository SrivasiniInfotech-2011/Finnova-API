using FluentValidation;
using Finnova.Models.Contracts.DebtCollectorMaster;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.CollectorMaster.Rules;
using Finnova.Service.Mappers;
using MediatR;

namespace Finnova.Service.CollectorMaster.Commands;

// ---------- Create ----------
public sealed record CreateDebtCollectorCommand(
    string Code, Guid EntityId, DebtCollectorType CollectorType, Guid? UserAccountId, string? Name, string? Address,
    Guid? LineOfBusinessId, Guid? BranchId, Guid? NextLevelUserId, Guid? SuperLevelUserId,
    IReadOnlyList<DebtCollectorTargetDto> Targets, string ActingUser) : IRequest<DebtCollectorResponse>;

public class CreateDebtCollectorCommandValidator : AbstractValidator<CreateDebtCollectorCommand>
{
    public CreateDebtCollectorCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("DC code is required.")
            .Must(c => string.IsNullOrWhiteSpace(c) || DebtCollectorMasterRules.IsValidCode(c))
            .WithMessage("DC code must be 1 to 10 characters: letters, digits, hyphen or underscore.");
        RuleFor(x => x.EntityId).NotEmpty().WithMessage("Debt Collector (Entity Master) is required.");
        RuleFor(x => x.CollectorType).IsInEnum().WithMessage("Collector type is invalid.");
        RuleFor(x => x.ActingUser).NotEmpty();
    }
}

public class CreateDebtCollectorCommandHandler(
    IDebtCollectorMasterRepository repository, CollectorChecks checks)
    : IRequestHandler<CreateDebtCollectorCommand, DebtCollectorResponse>
{
    public async Task<DebtCollectorResponse> Handle(CreateDebtCollectorCommand r, CancellationToken ct)
    {
        var code = DebtCollectorMasterRules.NormalizeCode(r.Code);
        if (await repository.CodeExistsAsync(code, null, ct))
            throw new DebtCollectorMasterConflictException("DC code must be unique.");

        var resolved = await checks.EnsureAsync(r.CollectorType, r.EntityId, r.UserAccountId, r.Name, r.Address,
            r.LineOfBusinessId, r.BranchId, r.NextLevelUserId, r.SuperLevelUserId, r.Targets, null, ct);

        var now = DateTime.UtcNow;
        var collector = new DebtCollectorMaster
        {
            Code = code, EntityId = r.EntityId, CollectorType = r.CollectorType, UserAccountId = resolved.UserId,
            Name = resolved.Name, Address = string.IsNullOrWhiteSpace(r.Address) ? null : r.Address.Trim(),
            LineOfBusinessId = r.LineOfBusinessId, BranchId = r.BranchId,
            NextLevelUserId = r.NextLevelUserId, SuperLevelUserId = r.SuperLevelUserId,
            IsActive = true, CreatedAtUtc = now, UpdatedAtUtc = now, CreatedBy = r.ActingUser, UpdatedBy = r.ActingUser,
            Targets = CollectorChecks.ToTargets(r.Targets),
        };
        await repository.AddAsync(collector, ct);
        await repository.AddAuditAsync(new DebtCollectorAuditEntry
        {
            CollectorId = collector.Id, Action = DebtCollectorAuditAction.Create, NewValues = DebtCollectorMasterMapper.AuditSnapshot(collector),
            Summary = $"Created collector '{collector.Code}'.", ChangedBy = r.ActingUser, ChangedAtUtc = now,
        }, ct);

        return collector.ToResponse(new Dictionary<Guid, EntityMaster> { [resolved.Entity.Id] = resolved.Entity });
    }
}

// ---------- Update ----------
public sealed record UpdateDebtCollectorCommand(
    Guid Id, Guid EntityId, Guid? UserAccountId, string? Name, string? Address, Guid? LineOfBusinessId, Guid? BranchId,
    Guid? NextLevelUserId, Guid? SuperLevelUserId, IReadOnlyList<DebtCollectorTargetDto> Targets, string ActingUser)
    : IRequest<DebtCollectorResponse>;

public class UpdateDebtCollectorCommandValidator : AbstractValidator<UpdateDebtCollectorCommand>
{
    public UpdateDebtCollectorCommandValidator()
    {
        RuleFor(x => x.EntityId).NotEmpty().WithMessage("Debt Collector (Entity Master) is required.");
        RuleFor(x => x.ActingUser).NotEmpty();
    }
}

public class UpdateDebtCollectorCommandHandler(
    IDebtCollectorMasterRepository repository, CollectorChecks checks)
    : IRequestHandler<UpdateDebtCollectorCommand, DebtCollectorResponse>
{
    public async Task<DebtCollectorResponse> Handle(UpdateDebtCollectorCommand r, CancellationToken ct)
    {
        var collector = await repository.GetAsync(r.Id, ct)
            ?? throw new DebtCollectorMasterNotFoundException($"Debt collector '{r.Id}' was not found.");

        var resolved = await checks.EnsureAsync(collector.CollectorType, r.EntityId, r.UserAccountId, r.Name, r.Address,
            r.LineOfBusinessId, r.BranchId, r.NextLevelUserId, r.SuperLevelUserId, r.Targets, collector.Id, ct);

        var before = DebtCollectorMasterMapper.AuditSnapshot(collector);
        collector.EntityId = r.EntityId;
        collector.UserAccountId = resolved.UserId;
        collector.Name = resolved.Name;
        collector.Address = string.IsNullOrWhiteSpace(r.Address) ? null : r.Address.Trim();
        collector.LineOfBusinessId = r.LineOfBusinessId;
        collector.BranchId = r.BranchId;
        collector.NextLevelUserId = r.NextLevelUserId;
        collector.SuperLevelUserId = r.SuperLevelUserId;
        collector.UpdatedAtUtc = DateTime.UtcNow;
        collector.UpdatedBy = r.ActingUser;
        await repository.ReplaceTargetsAsync(collector, CollectorChecks.ToTargets(r.Targets), ct);

        await repository.AddAuditAsync(new DebtCollectorAuditEntry
        {
            CollectorId = collector.Id, Action = DebtCollectorAuditAction.Update, OldValues = before,
            NewValues = DebtCollectorMasterMapper.AuditSnapshot(collector),
            Summary = $"Updated collector '{collector.Code}'.", ChangedBy = r.ActingUser, ChangedAtUtc = collector.UpdatedAtUtc,
        }, ct);

        return collector.ToResponse(new Dictionary<Guid, EntityMaster> { [resolved.Entity.Id] = resolved.Entity });
    }
}

// ---------- Activate / deactivate ----------
public sealed record SetDebtCollectorActiveCommand(Guid Id, bool IsActive, string ActingUser) : IRequest<DebtCollectorResponse>;

public class SetDebtCollectorActiveCommandHandler(IDebtCollectorMasterRepository repository)
    : IRequestHandler<SetDebtCollectorActiveCommand, DebtCollectorResponse>
{
    public async Task<DebtCollectorResponse> Handle(SetDebtCollectorActiveCommand r, CancellationToken ct)
    {
        var collector = await repository.GetAsync(r.Id, ct)
            ?? throw new DebtCollectorMasterNotFoundException($"Debt collector '{r.Id}' was not found.");

        if (collector.IsActive != r.IsActive)
        {
            var before = DebtCollectorMasterMapper.AuditSnapshot(collector);
            collector.IsActive = r.IsActive;
            collector.UpdatedAtUtc = DateTime.UtcNow;
            collector.UpdatedBy = r.ActingUser;
            await repository.SaveAsync(ct);
            await repository.AddAuditAsync(new DebtCollectorAuditEntry
            {
                CollectorId = collector.Id,
                Action = r.IsActive ? DebtCollectorAuditAction.Activate : DebtCollectorAuditAction.Deactivate,
                OldValues = before, NewValues = DebtCollectorMasterMapper.AuditSnapshot(collector),
                Summary = $"{(r.IsActive ? "Activated" : "Deactivated")} collector '{collector.Code}'.",
                ChangedBy = r.ActingUser, ChangedAtUtc = collector.UpdatedAtUtc,
            }, ct);
        }

        var entities = await repository.GetEntitiesByIdsAsync(new[] { collector.EntityId }, ct);
        return collector.ToResponse(entities);
    }
}
