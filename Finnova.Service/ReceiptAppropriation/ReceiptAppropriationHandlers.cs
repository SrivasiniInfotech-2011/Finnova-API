using System.Security.Claims;
using System.Text.Json;
using Finnova.Models.Contracts.ReceiptAppropriation;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Interfaces;
using Finnova.Service.ReceiptAppropriation.Ports;
using Finnova.Service.ReceiptAppropriation.Rules;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ReceiptAppropriationEntity = Finnova.Models.Domain.Entities.ReceiptAppropriation;

namespace Finnova.Service.ReceiptAppropriation;

public sealed record ShowAppropriationQuery(Guid ReceiptId, int Page, int PageSize, ClaimsPrincipal User) : IRequest<ShowAppropriationResponse>;
public sealed record SuggestAppropriationQuery(Guid ReceiptId, ClaimsPrincipal User, string CorrelationId) : IRequest<AppropriationPreviewResponse>;
public sealed record ConfirmAppropriationCommand(Guid ReceiptId, ConfirmAppropriationRequest Request, ClaimsPrincipal User, string Actor, string CorrelationId) : IRequest<ConfirmedAppropriationResponse>;

public sealed class ShowAppropriationQueryValidator : AbstractValidator<ShowAppropriationQuery>
{
    public ShowAppropriationQueryValidator()
    {
        RuleFor(x => x.ReceiptId).NotEmpty();
        RuleFor(x => x.Page).InclusiveBetween(1, 100000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 500);
    }
}

public sealed class SuggestAppropriationQueryValidator : AbstractValidator<SuggestAppropriationQuery>
{
    public SuggestAppropriationQueryValidator() => RuleFor(x => x.ReceiptId).NotEmpty();
}

public sealed class ConfirmAppropriationCommandValidator : AbstractValidator<ConfirmAppropriationCommand>
{
    public ConfirmAppropriationCommandValidator()
    {
        RuleFor(x => x.ReceiptId).NotEmpty();
        RuleFor(x => x.Request.ClientRequestId).NotEmpty();
        RuleFor(x => x.Request.Mode).IsInEnum();
        RuleFor(x => x.Request.Allocations).NotNull();
        RuleForEach(x => x.Request.Allocations).ChildRules(a =>
        {
            a.RuleFor(x => x.DueId).NotEmpty();
            a.RuleFor(x => x.AllocatedAmount).GreaterThanOrEqualTo(0m);
        });
    }
}

internal static class AppropriationAccess
{
    public static async Task<(ReceiptContext Receipt, IReadOnlyList<PendingDueProjection> Dues)> LoadAsync(
        Guid id,
        ClaimsPrincipal user,
        IReceiptContextPort receipts,
        IPendingDuePort dues,
        IAppropriationScopeResolver scope,
        CancellationToken ct)
    {
        var receipt = await receipts.GetAsync(id, ct)
            ?? throw new ReceiptAppropriationNotFoundException("Receipt was not found or is not accessible.");

        ValidateReceipt(receipt);
        if (!await receipts.CanAppropriateAsync(receipt, ct))
            throw new ReceiptAppropriationConflictException("ERR-APPROP-VALIDATION", "The receipt is not in a status that permits appropriation.");

        var businessScope = await scope.ResolveAsync(user, ct);
        if (!scope.CanAccess(businessScope, receipt))
            throw new ReceiptAppropriationForbiddenException("You are not authorized for this receipt appropriation scope.");

        var pending = await dues.GetEligibleAsync(receipt, ct);
        var eligible = pending
            .Where(x => x.CustomerId == receipt.CustomerId)
            .Where(x => string.Equals(x.Status, "Collectible", StringComparison.OrdinalIgnoreCase))
            .Where(x => x.OutstandingAmount > 0m)
            .ToArray();

        foreach (var due in eligible)
        {
            if (AppropriationCalculator.Money(due.OutstandingAmount) != due.OutstandingAmount)
                throw new ReceiptAppropriationValidationException("Pending Due amounts must have no more than two fractional digits.");
        }

        try
        {
            AppropriationCalculator.Order(eligible);
        }
        catch (InvalidOperationException ex)
        {
            throw new ReceiptAppropriationValidationException(ex.Message);
        }

        return (receipt, eligible);
    }

    private static void ValidateReceipt(ReceiptContext receipt)
    {
        if (!string.Equals(receipt.Currency, "INR", StringComparison.OrdinalIgnoreCase))
            throw new ReceiptAppropriationValidationException("Receipt currency must be INR.");
        if (receipt.Amount <= 0m || AppropriationCalculator.Money(receipt.Amount) != receipt.Amount)
            throw new ReceiptAppropriationValidationException("Receipt Document Amount must be positive and have no more than two fractional digits.");
        if (receipt.CustomerId == Guid.Empty || receipt.CompanyId == Guid.Empty || receipt.LineOfBusinessId == Guid.Empty)
            throw new ReceiptAppropriationValidationException("Receipt customer, Company, and Line of Business are required.");
    }
}

public sealed class ShowAppropriationQueryHandler(
    IReceiptContextPort receipts,
    IPendingDuePort dues,
    IAppropriationScopeResolver scope) : IRequestHandler<ShowAppropriationQuery, ShowAppropriationResponse>
{
    public async Task<ShowAppropriationResponse> Handle(ShowAppropriationQuery q, CancellationToken ct)
    {
        var (receipt, source) = await AppropriationAccess.LoadAsync(q.ReceiptId, q.User, receipts, dues, scope, ct);
        var ordered = AppropriationCalculator.Order(source);
        var items = ordered
            .Skip((q.Page - 1) * q.PageSize)
            .Take(q.PageSize)
            .Select(x => new ReceiptAppropriationDueResponse(
                x.Id, x.AccountId, x.AccountNumber, x.DueType, x.DueDate,
                x.OutstandingAmount, 0m, x.OutstandingAmount, "INR", x.Version))
            .ToArray();
        var totalPages = Math.Max(1, (int)Math.Ceiling(ordered.Count / (double)q.PageSize));
        return new(
            receipt.Id, receipt.CustomerId, receipt.CompanyId, receipt.LineOfBusinessId, receipt.Amount,
            items, ordered.Count, q.Page, q.PageSize, totalPages,
            new(receipt.Amount, 0m, 0m, receipt.Amount, true), receipt.Version, Fingerprint(receipt, ordered));
    }

    internal static string Fingerprint(ReceiptContext receipt, IEnumerable<PendingDueProjection> dues)
        => $"{receipt.Version}|{Fingerprint(dues)}";

    internal static string Fingerprint(IEnumerable<PendingDueProjection> dues)
        => string.Join('|', AppropriationCalculator.Order(dues).Select(x => $"{x.Id}:{x.Version}"));
}

public sealed class SuggestAppropriationQueryHandler(
    IReceiptContextPort receipts,
    IPendingDuePort dues,
    IAppropriationRuleResolver rules,
    IAppropriationScopeResolver scope) : IRequestHandler<SuggestAppropriationQuery, AppropriationPreviewResponse>
{
    public async Task<AppropriationPreviewResponse> Handle(SuggestAppropriationQuery q, CancellationToken ct)
    {
        var (receipt, source) = await AppropriationAccess.LoadAsync(q.ReceiptId, q.User, receipts, dues, scope, ct);
        var loadedRule = await LoadRuleAsync(receipt, rules, ct);
        var rule = loadedRule.Rule;
        CalculationResult calculation;
        try
        {
            calculation = AppropriationCalculator.Calculate(receipt.Amount, source, rule!);
        }
        catch (InvalidOperationException ex)
        {
            throw new ReceiptAppropriationRuleException(ex.Message);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new ReceiptAppropriationValidationException(ex.Message);
        }

        var lines = calculation.Lines.Select(ToResponse).ToArray();
        var summary = new AppropriationRuleSummary(
            rule.Id,
            rule.Version,
            rule.Direction,
            rule.FullDue,
            rule.Details.OrderBy(x => x.Order)
                .Select(x => new AppropriationRuleDetailResponse(x.Id, x.DueType, x.Percentage, x.Order, x.CashFlowDueTypeCode))
                .ToArray(),
            loadedRule.Evidence.ResolverContractVersion,
            loadedRule.Evidence.LineOfBusinessId,
            loadedRule.Evidence.UsedGlobalFallback);
        return new(
            receipt.Id, receipt.CustomerId, receipt.CompanyId, receipt.LineOfBusinessId, receipt.Amount,
            AppropriationMode.Suggest, lines, summary,
            new(receipt.Amount, calculation.DueTotal, calculation.Residual, calculation.Residual, calculation.Reconciles),
            receipt.Version, rule.Version, ShowAppropriationQueryHandler.Fingerprint(receipt, source), DateTime.UtcNow, q.CorrelationId);
    }

    internal static async Task<(AppropriationRuleProjection Rule, AppropriationRuleResolutionResult Evidence)> LoadRuleAsync(
        ReceiptContext receipt,
        IAppropriationRuleResolver rules,
        CancellationToken ct)
    {
        var resolved = await rules.ResolveAsync(receipt.CompanyId, receipt.LineOfBusinessId, ct);
        const string supportedResolverContract = "1.0";
        if (!string.Equals(resolved.ResolverContractVersion, supportedResolverContract, StringComparison.Ordinal))
            throw new ReceiptAppropriationRuleException("The FINNOVA-67 resolver contract version is not supported.");
        if (!string.Equals(resolved.Status, "Resolved", StringComparison.Ordinal) ||
            resolved.RuleId is null || resolved.RuleVersionId is null ||
            resolved.Direction is null || resolved.FullDue is null ||
            resolved.Details.Count == 0)
        {
            throw new ReceiptAppropriationRuleException(resolved.ErrorCode switch
            {
                "ERR-APPROP-RULE-NOT-FOUND" => "No active appropriation rule is configured.",
                "ERR-APPROP-RULE-AMBIGUOUS" => "Multiple active appropriation rules match the receipt.",
                _ => "The active FINNOVA-67 appropriation rule is invalid."
            });
        }

        var rule = new AppropriationRuleProjection(
            resolved.RuleId.Value,
            resolved.VersionNumber?.ToString() ?? resolved.RuleVersionId.Value.ToString("N"),
            resolved.CompanyId,
            resolved.LineOfBusinessId ?? receipt.LineOfBusinessId,
            resolved.Direction.Value,
            resolved.FullDue.Value,
            true,
            resolved.Details.OrderBy(x => x.Order).ToArray(),
            resolved.ResolverContractVersion,
            resolved.LineOfBusinessId,
            resolved.UsedGlobalFallback);
        return (rule, resolved);
    }

    private static ReceiptAppropriationDueResponse ToResponse(AllocationLine x)
        => new(x.DueId, x.AccountId, x.AccountNumber, x.DueType, x.DueDate,
            x.OutstandingAmount, x.AllocatedAmount, AppropriationCalculator.Money(x.OutstandingAmount - x.AllocatedAmount),
            "INR", x.DueVersion, x.RuleDetailId, x.RuleOrder, x.TargetAmount);
}

public sealed class ConfirmAppropriationCommandHandler(
    IReceiptContextPort receipts,
    IPendingDuePort dues,
    IAppropriationRuleResolver rules,
    IAdvanceAccountPort advance,
    IAppropriationScopeResolver scope,
    IReceiptAppropriationRepository repository,
    IApplicationUnitOfWork uow) : IRequestHandler<ConfirmAppropriationCommand, ConfirmedAppropriationResponse>
{
    public async Task<ConfirmedAppropriationResponse> Handle(ConfirmAppropriationCommand c, CancellationToken ct)
    {
        ValidateRequestShape(c.Request);

        // Resolve the receipt and business scope before any idempotency lookup. A known
        // client key must not reveal an appropriation to an out-of-scope caller.
        var (receipt, source) = await AppropriationAccess.LoadAsync(c.ReceiptId, c.User, receipts, dues, scope, ct);
        var existingByRequest = await repository.FindByClientRequestIdAsync(c.Request.ClientRequestId, ct);
        if (existingByRequest is not null)
        {
            if (!MatchesExisting(existingByRequest, c))
                throw new ReceiptAppropriationConflictException(ReceiptAppropriationErrorCodes.IdempotencyConflict, "The client request identifier was already used with a different payload.");
            return Map(existingByRequest, c.CorrelationId);
        }

        var existingForReceipt = await repository.FindByReceiptIdAsync(c.ReceiptId, ct);
        if (existingForReceipt is not null)
            throw new ReceiptAppropriationConflictException(ReceiptAppropriationErrorCodes.AlreadyConfirmed, "The receipt already has a confirmed appropriation.");

        var currentFingerprint = ShowAppropriationQueryHandler.Fingerprint(receipt, source);
        if (string.IsNullOrWhiteSpace(c.Request.PreviewDueFingerprint) ||
            !string.Equals(c.Request.PreviewDueFingerprint, currentFingerprint, StringComparison.Ordinal))
            throw new ReceiptAppropriationConflictException(ReceiptAppropriationErrorCodes.StaleData, "Pending Due or Receipt data changed. Refresh the appropriation and retry.");

        var byId = source.ToDictionary(x => x.Id);
        var rows = c.Request.Allocations.ToArray();
        if (rows.Select(x => x.DueId).Distinct().Count() != rows.Length)
            throw new ReceiptAppropriationReconciliationException("Each Pending Due may be allocated only once.");
        if (rows.Any(x => !byId.ContainsKey(x.DueId)))
            throw new ReceiptAppropriationReconciliationException("An allocation references an ineligible Pending Due.");
        if (rows.Any(x => x.AllocatedAmount < 0m || AppropriationCalculator.Money(x.AllocatedAmount) != x.AllocatedAmount))
            throw new ReceiptAppropriationValidationException("Allocation amounts must be non-negative INR values with no more than two fractional digits.");
        if (rows.Any(x => x.AllocatedAmount > byId[x.DueId].OutstandingAmount))
            throw new ReceiptAppropriationReconciliationException("An allocation exceeds the current pending due balance.");

        AppropriationRuleProjection? rule = null;
        AppropriationRuleResolutionResult? ruleEvidence = null;
        IReadOnlyDictionary<Guid, AllocationLine> suggestedLines = new Dictionary<Guid, AllocationLine>();
        if (c.Request.Mode == AppropriationMode.Suggest)
        {
            var loadedRule = await SuggestAppropriationQueryHandler.LoadRuleAsync(receipt, rules, ct);
            rule = loadedRule.Rule;
            ruleEvidence = loadedRule.Evidence;
            if (string.IsNullOrWhiteSpace(c.Request.PreviewRuleVersion) ||
                !string.Equals(c.Request.PreviewRuleVersion, rule.Version, StringComparison.Ordinal))
                throw new ReceiptAppropriationConflictException(ReceiptAppropriationErrorCodes.StaleData, "The appropriation rule changed. Refresh the suggestion and retry.");

            CalculationResult calculation;
            try
            {
                calculation = AppropriationCalculator.Calculate(receipt.Amount, source, rule!);
            }
            catch (InvalidOperationException ex)
            {
                throw new ReceiptAppropriationRuleException(ex.Message);
            }
            suggestedLines = calculation.Lines.ToDictionary(x => x.DueId);
            var submitted = rows.Where(x => x.AllocatedAmount > 0m).ToDictionary(x => x.DueId, x => x.AllocatedAmount);
            if (submitted.Count != suggestedLines.Count || submitted.Any(x => !suggestedLines.TryGetValue(x.Key, out var line) || line.AllocatedAmount != x.Value))
                throw new ReceiptAppropriationReconciliationException("Suggest allocations are stale or do not match the active appropriation rule.");
        }

        var positiveRows = rows.Where(x => x.AllocatedAmount > 0m).ToArray();
        var dueTotal = AppropriationCalculator.Money(positiveRows.Sum(x => x.AllocatedAmount));
        if (dueTotal > receipt.Amount)
            throw new ReceiptAppropriationReconciliationException("Total allocated amount exceeds Receipt Document Amount");
        var residual = AppropriationCalculator.Money(receipt.Amount - dueTotal);
        AdvanceAccountProjection? advanceAccount = null;
        if (residual > 0m)
        {
            if (!c.Request.AcceptResidualTransfer)
                throw new ReceiptAppropriationAdvanceAccountException("Residual transfer to the Advance Account must be accepted.");
            advanceAccount = await advance.GetActiveAsync(receipt.CompanyId, receipt.CustomerId, ct)
                ?? throw new ReceiptAppropriationAdvanceAccountException("The Advance Account is not configured.");
            if (!advanceAccount.IsActive || !string.Equals(advanceAccount.Currency, "INR", StringComparison.OrdinalIgnoreCase))
                throw new ReceiptAppropriationAdvanceAccountException("The active Advance Account is not configured for INR.");
        }

        var evidenceJson = ruleEvidence is null
            ? null
            : JsonSerializer.Serialize(new
            {
                ruleEvidence.ResolverContractVersion,
                ruleEvidence.CompanyId,
                ruleEvidence.LineOfBusinessId,
                ruleEvidence.UsedGlobalFallback,
                Details = ruleEvidence.Details.OrderBy(x => x.Order)
            });

        var entity = new ReceiptAppropriationEntity
        {
            ReceiptId = receipt.Id,
            ClientRequestId = c.Request.ClientRequestId,
            Mode = c.Request.Mode,
            ReceiptAmount = receipt.Amount,
            DueAllocationTotal = dueTotal,
            AdvanceAccountAmount = residual,
            ResidualAmount = residual,
            CustomerId = receipt.CustomerId,
            CompanyId = receipt.CompanyId,
            LineOfBusinessId = receipt.LineOfBusinessId,
            RuleId = rule?.Id,
            RuleVersion = rule?.Version,
            RuleDirection = rule?.Direction,
            FullDue = rule?.FullDue,
            ResolverContractVersion = ruleEvidence?.ResolverContractVersion,
            MatchedLineOfBusinessId = ruleEvidence?.LineOfBusinessId,
            UsedGlobalFallback = ruleEvidence?.UsedGlobalFallback,
            RuleEvidenceJson = evidenceJson,
            ConfirmedBy = c.Actor,
            ConfirmedAtUtc = DateTime.UtcNow
        };

        foreach (var row in positiveRows)
        {
            var due = byId[row.DueId];
            suggestedLines.TryGetValue(row.DueId, out var evidence);
            entity.Allocations.Add(new ReceiptAllocation
            {
                PendingDueId = due.Id,
                AccountId = due.AccountId,
                AccountNumber = due.AccountNumber,
                CustomerId = due.CustomerId,
                CashFlowDueType = due.DueType,
                DueDate = due.DueDate,
                AllocatedAmount = row.AllocatedAmount,
                OutstandingAmountAtConfirm = due.OutstandingAmount,
                RuleDetailId = evidence?.RuleDetailId,
                RuleOrder = evidence?.RuleOrder,
                TargetAmount = evidence?.TargetAmount,
                DueRowVersionAtConfirm = due.Version
            });
        }

        if (advanceAccount is not null)
            entity.AdvanceAccountAllocation = new AdvanceAccountAllocation
            {
                AdvanceAccountId = advanceAccount.Id,
                Amount = residual,
                CompanyId = receipt.CompanyId,
                CustomerId = receipt.CustomerId,
                Currency = "INR"
            };

        var audit = new AppropriationAuditEntry
        {
            ReceiptId = receipt.Id,
            ReceiptAppropriationId = entity.Id,
            ClientRequestId = entity.ClientRequestId,
            Mode = entity.Mode.ToString(),
            Actor = c.Actor,
            CorrelationId = c.CorrelationId,
            DueAllocationTotal = dueTotal,
            AdvanceAccountAmount = residual,
            ResidualAmount = residual,
            RuleId = entity.RuleId,
            RuleVersion = entity.RuleVersion,
            ResolverContractVersion = entity.ResolverContractVersion,
            MatchedLineOfBusinessId = entity.MatchedLineOfBusinessId,
            UsedGlobalFallback = entity.UsedGlobalFallback,
            RuleEvidenceJson = entity.RuleEvidenceJson
        };

        try
        {
            await using var transaction = await uow.BeginTransactionAsync(ct);
            if (entity.Allocations.Count > 0)
                await dues.ReserveAsync(entity.Allocations.Select(x => new DueReservation(x.PendingDueId, x.AllocatedAmount, x.DueRowVersionAtConfirm)).ToArray(), ct);
            await repository.AddAsync(entity, ct);
            await repository.AddAuditAsync(audit, ct);
            await uow.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ReceiptAppropriationConflictException(ReceiptAppropriationErrorCodes.Concurrency, "The appropriation was changed by another request. Refresh and retry.");
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintConflict(ex))
        {
            var code = ex.ToString().Contains("ClientRequestId", StringComparison.OrdinalIgnoreCase)
                ? ReceiptAppropriationErrorCodes.IdempotencyConflict
                : ReceiptAppropriationErrorCodes.AlreadyConfirmed;
            var message = code == ReceiptAppropriationErrorCodes.IdempotencyConflict
                ? "The client request identifier was already used by another confirmation."
                : "The receipt already has a confirmed appropriation.";
            throw new ReceiptAppropriationConflictException(code, message);
        }

        return Map(entity, c.CorrelationId, audit.Id);
    }

    private static bool IsUniqueConstraintConflict(DbUpdateException exception)
        => exception.ToString().Contains("duplicate", StringComparison.OrdinalIgnoreCase) ||
           exception.ToString().Contains("unique", StringComparison.OrdinalIgnoreCase) ||
           exception.ToString().Contains("IX_receipt_appropriations", StringComparison.OrdinalIgnoreCase);

    private static void ValidateRequestShape(ConfirmAppropriationRequest request)
    {
        if (!Enum.IsDefined(request.Mode))
            throw new ReceiptAppropriationValidationException("Appropriation mode is not supported.");
        if (request.ClientRequestId == Guid.Empty)
            throw new ReceiptAppropriationValidationException("Client request identifier is required.");
        if (request.Allocations is null)
            throw new ReceiptAppropriationValidationException("Allocations are required.");
    }

    private static bool MatchesExisting(ReceiptAppropriationEntity existing, ConfirmAppropriationCommand command)
    {
        if (existing.ReceiptId != command.ReceiptId || existing.Mode != command.Request.Mode)
            return false;

        var requested = command.Request.Allocations
            .Where(x => x.AllocatedAmount > 0m)
            .OrderBy(x => x.DueId)
            .ToArray();
        var persisted = existing.Allocations
            .OrderBy(x => x.PendingDueId)
            .ToArray();
        if (requested.Length != persisted.Length ||
            requested.Where((x, index) => x.DueId != persisted[index].PendingDueId || x.AllocatedAmount != persisted[index].AllocatedAmount).Any())
            return false;

        return existing.AdvanceAccountAmount > 0m == command.Request.AcceptResidualTransfer;
    }

    private static ReceiptAppropriationDueResponse ToResponse(ReceiptAllocation x)
        => new(x.PendingDueId, x.AccountId, x.AccountNumber, x.CashFlowDueType, x.DueDate,
            x.OutstandingAmountAtConfirm, x.AllocatedAmount,
            AppropriationCalculator.Money(x.OutstandingAmountAtConfirm - x.AllocatedAmount),
            "INR", x.DueRowVersionAtConfirm, x.RuleDetailId, x.RuleOrder, x.TargetAmount);

    private static ConfirmedAppropriationResponse Map(ReceiptAppropriationEntity x, string correlation, Guid? auditId = null)
        => new(x.Id, x.ReceiptId, x.ClientRequestId, x.Mode, x.Allocations.Select(ToResponse).ToArray(),
            new(x.ReceiptAmount, x.DueAllocationTotal, x.AdvanceAccountAmount, x.ResidualAmount, true),
            x.ConfirmedAtUtc, x.Status, x.ConfirmedBy, auditId, correlation);
}
