using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Finnova.Models.Contracts.ChallanRuleSets;
using Finnova.Models.Domain.Entities;
using ChallanRuleSetEntity = Finnova.Models.Domain.Entities.ChallanRuleSet;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Repository.Context;
using Finnova.Repository.Interfaces;
using Finnova.Service.ChallanRuleSet.Domain;
using Finnova.Service.ChallanRuleSet.Ports;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Finnova.Service.ChallanRuleSet.Commands;

internal static class ChallanRuleSetCommandSupport
{
    public static async Task<(LineOfBusinessReference Lob, LocationReference Location, DepositBankAccountReference Account, List<(string Key, bool IsOthers)> Rows)> ValidateAsync(
        Guid lobId, Guid branchId, string bankCode, bool active, DateOnly from, DateOnly? to, IReadOnlyList<ChallanRuleSetRowRequest> rows,
        ILineOfBusinessReference lobs, ILocationReference locations, IDepositBankAccountReference accounts, IDraweeBankReference banks,
        IChallanRuleSetRepository repository, Guid? excludingId, CancellationToken ct)
    {
        if (rows.Count == 0) throw new ChallanRuleSetValidationException("At least one Drawee Bank is required.");
        if (to < from) throw new ChallanRuleSetValidationException("Effective To cannot be earlier than Effective From.");
        var lob = await lobs.GetAsync(lobId, ct) ?? throw new ChallanRuleSetValidationException("Line of Business does not exist or is inactive.");
        if (!lob.IsActive) throw new ChallanRuleSetValidationException("Line of Business does not exist or is inactive.");
        var location = await locations.GetLevelFiveAsync(branchId, ct) ?? throw new ChallanRuleSetValidationException("Location does not exist, is inactive, or is not a level-5 Location.");
        if (!location.IsActive || location.Level != 5) throw new ChallanRuleSetValidationException("Location does not exist, is inactive, or is not a level-5 Location.");
        var code = bankCode.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code)) throw new ChallanRuleSetValidationException("Deposit Bank Code is required.");
        var accountMatches = await accounts.GetActiveByCodeAsync(code, branchId, ct);
        if (accountMatches.Count == 0) throw new ChallanRuleSetConfigurationException("No active deposit-bank account exists for the selected Deposit Bank Code.");
        if (accountMatches.Count != 1) throw new ChallanRuleSetConfigurationException("Multiple active deposit-bank accounts exist for the selected Deposit Bank Code.");
        if (active && await repository.ActiveSetExistsAsync(lobId, branchId, code, excludingId, ct)) throw new ChallanRuleSetConflictException("An active Challan Rule Set already exists for this LOB, Location, and Deposit Bank Code.");
        var normalized = new List<(string Key, bool IsOthers)>();
        foreach (var row in rows)
        {
            var key = DraweeBankKeyNormalizer.Normalize(row.DraweeBankKey);
            if (normalized.Any(x => x.Key == key)) throw new ChallanRuleSetConflictException("Duplicate Drawee Bank rows are not allowed.");
            if (key != DraweeBankKeyNormalizer.Others && await banks.GetByCodeAsync(key, ct) is not { IsActive: true }) throw new ChallanRuleSetValidationException($"Drawee Bank '{key}' does not exist or is inactive.");
            if (active && key != DraweeBankKeyNormalizer.Others && await repository.ActiveConcreteKeyExistsAsync(lobId, branchId, key, excludingId, ct)) throw new ChallanRuleSetConflictException("Drawee bank is already mapped for this LOB and Location.");
            if (active && key == DraweeBankKeyNormalizer.Others && await repository.ActiveOthersExistsAsync(lobId, branchId, excludingId, ct)) throw new ChallanRuleSetConflictException("OTHERS is already mapped for this LOB and Location.");
            normalized.Add((key, key == DraweeBankKeyNormalizer.Others));
        }
        return (lob, location, accountMatches[0], normalized);
    }

    public static string Fingerprint<T>(T request) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(request))));
    public static ChallanRuleSetResponse ToResponse(ChallanRuleSetEntity set, string lob, string location) => set.ToResponse(lob, location);
}

public sealed class GetChallanRuleSetsHandler(IChallanRuleSetRepository repository, ILineOfBusinessReference lobs, ILocationReference locations) : IRequestHandler<GetChallanRuleSetsQuery, PagedChallanRuleSetResponse>
{
    public async Task<PagedChallanRuleSetResponse> Handle(GetChallanRuleSetsQuery q, CancellationToken ct)
    {
        var page = Math.Max(1, q.Page); var size = q.PageSize is < 1 or > 100 ? 25 : q.PageSize;
        var result = await repository.GetPagedAsync(q.Search, q.IsActive, page, size, ct);
        var items = new List<ChallanRuleSetResponse>();
        foreach (var set in result.Items)
        {
            var lob = await lobs.GetAsync(set.LineOfBusinessId, ct) ?? throw new ChallanRuleSetDependencyException("Line of Business could not be loaded.");
            var location = await locations.GetLevelFiveAsync(set.BranchId, ct) ?? throw new ChallanRuleSetDependencyException("Location could not be loaded.");
            items.Add(set.ToResponse(lob.Name, location.Name));
        }
        return new(items, page, size, result.Total);
    }
}

public sealed class GetChallanRuleSetHandler(IChallanRuleSetRepository repository, ILineOfBusinessReference lobs, ILocationReference locations) : IRequestHandler<GetChallanRuleSetQuery, ChallanRuleSetResponse>
{
    public async Task<ChallanRuleSetResponse> Handle(GetChallanRuleSetQuery q, CancellationToken ct)
    {
        var set = await repository.GetDetailAsync(q.SetId, ct) ?? throw new ChallanRuleSetNotFoundException("Challan Rule Set was not found.");
        var lob = await lobs.GetAsync(set.LineOfBusinessId, ct) ?? throw new ChallanRuleSetDependencyException("Line of Business could not be loaded.");
        var location = await locations.GetLevelFiveAsync(set.BranchId, ct) ?? throw new ChallanRuleSetDependencyException("Location could not be loaded.");
        return set.ToResponse(lob.Name, location.Name);
    }
}

public sealed class GetChallanRuleSetAuditHandler(IChallanRuleSetAuditRepository repository) : IRequestHandler<GetChallanRuleSetAuditQuery, IReadOnlyList<ChallanRuleSetAuditResponse>>
{
    public async Task<IReadOnlyList<ChallanRuleSetAuditResponse>> Handle(GetChallanRuleSetAuditQuery q, CancellationToken ct)
        => (await repository.GetAsync(q.SetId, ct)).Select(x => new ChallanRuleSetAuditResponse(x.Id, x.ChallanRuleSetId, x.MappingRowId, x.Operation, x.BeforeSnapshot, x.AfterSnapshot, x.ChangedBy, x.ChangedAtUtc, x.RuleVersion)).ToArray();
}

public sealed class CreateChallanRuleSetHandler(IChallanRuleSetRepository repository, IChallanRuleSetAuditRepository audit, IChallanRuleSetIdempotencyRepository idempotency, ILineOfBusinessReference lobs, ILocationReference locations, IDraweeBankReference banks, IDepositBankAccountReference accounts, FinnovaDbContext db) : IRequestHandler<CreateChallanRuleSetCommand, ChallanRuleSetResponse>
{
    public async Task<ChallanRuleSetResponse> Handle(CreateChallanRuleSetCommand message, CancellationToken ct)
    {
        var request = message.Request; var fingerprint = ChallanRuleSetCommandSupport.Fingerprint(request);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (db.Database.ProviderName?.Contains("SqlServer", StringComparison.OrdinalIgnoreCase) == true) await db.Database.ExecuteSqlRawAsync("SET TRANSACTION ISOLATION LEVEL SERIALIZABLE", ct);
        var prior = await idempotency.FindAsync("Create", request.IdempotencyKey, ct);
        if (prior is not null) { if (prior.RequestFingerprint != fingerprint) throw new ChallanRuleSetConflictException("The Idempotency_Key is already used for different data."); return JsonSerializer.Deserialize<ChallanRuleSetResponse>(prior.ResultJson)!; }
        var validated = await ChallanRuleSetCommandSupport.ValidateAsync(request.LineOfBusinessId, request.BranchId, request.DepositBankCode, request.IsActive, request.EffectiveFrom, request.EffectiveTo, request.DraweeBankRows, lobs, locations, accounts, banks, repository, null, ct);
        var set = new ChallanRuleSetEntity { LineOfBusinessId = request.LineOfBusinessId, BranchId = request.BranchId, DepositBankCode = request.DepositBankCode.Trim().ToUpperInvariant(), DepositBankAccountId = validated.Account.Id, DepositBankNameSnapshot = validated.Account.DepositBankName, AccountNumberSnapshot = validated.Account.AccountNumber, DepositBankBranchSnapshot = validated.Account.BranchName, MicrCodeSnapshot = validated.Account.MicrCode, GlCodeSnapshot = validated.Account.GlCode, SlCodeSnapshot = validated.Account.SlCode, Lifecycle = request.IsActive ? ChallanRuleSetLifecycle.Active : ChallanRuleSetLifecycle.Inactive, EffectiveFrom = request.EffectiveFrom, EffectiveTo = request.EffectiveTo };
        foreach (var row in validated.Rows) set.DraweeBankRows.Add(new DraweeBankMappingRow { ChallanRuleSetId = set.Id, DraweeBankKey = row.Key, IsOthers = row.IsOthers });
        await repository.AddAsync(set, ct);
        await db.SaveChangesAsync(ct);
        var response = set.ToResponse(validated.Lob.Name, validated.Location.Name);
        await audit.AddAsync(new ChallanRuleSetAuditEntry { ChallanRuleSetId = set.Id, Operation = "CreateSet", AfterSnapshot = JsonSerializer.Serialize(set), ChangedBy = message.ActorId, RuleVersion = set.RunningRuleVersion }, ct);
        await idempotency.AddAsync(new ChallanRuleSetIdempotency { Operation = "Create", Key = request.IdempotencyKey, RequestFingerprint = fingerprint, ResultJson = JsonSerializer.Serialize(response) }, ct);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return response;
    }
}

public sealed class UpdateChallanRuleSetHandler(IChallanRuleSetRepository repository, IChallanRuleSetAuditRepository audit, IChallanRuleSetIdempotencyRepository idempotency, ILineOfBusinessReference lobs, ILocationReference locations, IDraweeBankReference banks, IDepositBankAccountReference accounts, FinnovaDbContext db) : IRequestHandler<UpdateChallanRuleSetCommand, ChallanRuleSetResponse>
{
    public async Task<ChallanRuleSetResponse> Handle(UpdateChallanRuleSetCommand message, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (db.Database.ProviderName?.Contains("SqlServer", StringComparison.OrdinalIgnoreCase) == true) await db.Database.ExecuteSqlRawAsync("SET TRANSACTION ISOLATION LEVEL SERIALIZABLE", ct);
        var set = await repository.GetDetailAsync(message.SetId, ct) ?? throw new ChallanRuleSetNotFoundException("Challan Rule Set was not found.");
        if (set.RunningRuleVersion != message.Request.ExpectedRuleVersion) throw new ChallanRuleSetConcurrencyException("The Challan Rule Set was changed by another user.");
        var fingerprint = ChallanRuleSetCommandSupport.Fingerprint(message.Request); var prior = await idempotency.FindAsync("Update", message.Request.IdempotencyKey, ct);
        if (prior is not null) { if (prior.RequestFingerprint != fingerprint) throw new ChallanRuleSetConflictException("The Idempotency_Key is already used for different data."); return JsonSerializer.Deserialize<ChallanRuleSetResponse>(prior.ResultJson)!; }
        var v = await ChallanRuleSetCommandSupport.ValidateAsync(set.LineOfBusinessId, message.Request.BranchId, message.Request.DepositBankCode, message.Request.IsActive, message.Request.EffectiveFrom, message.Request.EffectiveTo, message.Request.DraweeBankRows, lobs, locations, accounts, banks, repository, set.Id, ct);
        var before = JsonSerializer.Serialize(set); set.BranchId = message.Request.BranchId; set.DepositBankCode = message.Request.DepositBankCode.Trim().ToUpperInvariant(); set.DepositBankAccountId = v.Account.Id; set.DepositBankNameSnapshot = v.Account.DepositBankName; set.AccountNumberSnapshot = v.Account.AccountNumber; set.DepositBankBranchSnapshot = v.Account.BranchName; set.MicrCodeSnapshot = v.Account.MicrCode; set.GlCodeSnapshot = v.Account.GlCode; set.SlCodeSnapshot = v.Account.SlCode; set.Lifecycle = message.Request.IsActive ? ChallanRuleSetLifecycle.Active : ChallanRuleSetLifecycle.Inactive; set.EffectiveFrom = message.Request.EffectiveFrom; set.EffectiveTo = message.Request.EffectiveTo; set.RunningRuleVersion++; set.UpdatedAtUtc = DateTime.UtcNow;
        foreach (var row in set.DraweeBankRows) { var wanted = v.Rows.Any(x => x.Key == row.DraweeBankKey); row.IsActive = wanted; row.UpdatedAtUtc = DateTime.UtcNow; }
        foreach (var row in v.Rows.Where(x => set.DraweeBankRows.All(existing => existing.DraweeBankKey != x.Key))) set.DraweeBankRows.Add(new DraweeBankMappingRow { ChallanRuleSetId = set.Id, DraweeBankKey = row.Key, IsOthers = row.IsOthers });
        var response = set.ToResponse(v.Lob.Name, v.Location.Name);
        await audit.AddAsync(new ChallanRuleSetAuditEntry { ChallanRuleSetId = set.Id, Operation = "UpdateSet", BeforeSnapshot = before, AfterSnapshot = JsonSerializer.Serialize(set), ChangedBy = message.ActorId, RuleVersion = set.RunningRuleVersion }, ct);
        await idempotency.AddAsync(new ChallanRuleSetIdempotency { Operation = "Update", Key = message.Request.IdempotencyKey, RequestFingerprint = fingerprint, ResultJson = JsonSerializer.Serialize(response) }, ct);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return response;
    }
}

public sealed class ChallanRuleSetLifecycleHandler(IChallanRuleSetRepository repository, IChallanRuleSetAuditRepository audit, IChallanRuleSetIdempotencyRepository idempotency, ILineOfBusinessReference lobs, ILocationReference locations, FinnovaDbContext db) : IRequestHandler<ActivateChallanRuleSetCommand, ChallanRuleSetResponse>, IRequestHandler<InactivateChallanRuleSetCommand, ChallanRuleSetResponse>
{
    public Task<ChallanRuleSetResponse> Handle(ActivateChallanRuleSetCommand c, CancellationToken ct) => HandleCore(c.SetId, c.Request, true, c.ActorId, ct);
    public Task<ChallanRuleSetResponse> Handle(InactivateChallanRuleSetCommand c, CancellationToken ct) => HandleCore(c.SetId, c.Request, false, c.ActorId, ct);
    private async Task<ChallanRuleSetResponse> HandleCore(Guid id, SetChallanRuleSetActiveRequest request, bool active, string actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (db.Database.ProviderName?.Contains("SqlServer", StringComparison.OrdinalIgnoreCase) == true) await db.Database.ExecuteSqlRawAsync("SET TRANSACTION ISOLATION LEVEL SERIALIZABLE", ct);
        var set = await repository.GetDetailAsync(id, ct) ?? throw new ChallanRuleSetNotFoundException("Challan Rule Set was not found.");
        if (set.RunningRuleVersion != request.ExpectedRuleVersion) throw new ChallanRuleSetConcurrencyException("The Challan Rule Set was changed by another user.");
        var operation = active ? "Activate" : "Inactivate"; var fingerprint = ChallanRuleSetCommandSupport.Fingerprint(request); var prior = await idempotency.FindAsync(operation, request.IdempotencyKey, ct);
        if (prior is not null) { if (prior.RequestFingerprint != fingerprint) throw new ChallanRuleSetConflictException("The Idempotency_Key is already used for different data."); return JsonSerializer.Deserialize<ChallanRuleSetResponse>(prior.ResultJson)!; }
        if (active && await repository.ActiveSetExistsAsync(set.LineOfBusinessId, set.BranchId, set.DepositBankCode, set.Id, ct)) throw new ChallanRuleSetConflictException("An active Challan Rule Set already exists for this LOB, Location, and Deposit Bank Code.");
        set.Lifecycle = active ? ChallanRuleSetLifecycle.Active : ChallanRuleSetLifecycle.Inactive; set.RunningRuleVersion++; set.UpdatedAtUtc = DateTime.UtcNow;
        var lob = await lobs.GetAsync(set.LineOfBusinessId, ct) ?? throw new ChallanRuleSetDependencyException("Line of Business could not be loaded."); var location = await locations.GetLevelFiveAsync(set.BranchId, ct) ?? throw new ChallanRuleSetDependencyException("Location could not be loaded."); var response = set.ToResponse(lob.Name, location.Name);
        await audit.AddAsync(new ChallanRuleSetAuditEntry { ChallanRuleSetId = id, Operation = operation, ChangedBy = actor, RuleVersion = set.RunningRuleVersion }, ct);
        await idempotency.AddAsync(new ChallanRuleSetIdempotency { Operation = operation, Key = request.IdempotencyKey, RequestFingerprint = fingerprint, ResultJson = JsonSerializer.Serialize(response) }, ct); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return response;
    }
}
