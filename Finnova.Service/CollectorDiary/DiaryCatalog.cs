using Finnova.Models.Contracts.DebtCollectorDiary;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Interfaces;

namespace Finnova.Service.CollectorDiary;

/// <summary>Remark types and sub-types from Lookup Master (module Collections), assumption A17.</summary>
internal static class DiaryCatalog
{
    /// <summary>Active types with their active sub-types, in Lookup Master display order. A sub-type of an inactive type is left out.</summary>
    public static async Task<List<RemarkTypeOption>> LoadAsync(ILookupReferencePort lookups, CancellationToken ct)
    {
        var types = await lookups.GetActiveAsync(DiaryRules.LookupModule, DiaryRules.TypeLookupType, ct);
        var subs = await lookups.GetActiveAsync(DiaryRules.LookupModule, DiaryRules.SubTypeLookupType, ct);
        var byType = subs
            .Select(s => (Parts: DiaryRules.SplitSubTypeLookupCode(s.Code), Item: s))
            .Where(x => x.Parts is not null && x.Parts.Value.SubType.Length <= DiaryRules.MaxTypeCodeLength)
            .GroupBy(x => x.Parts!.Value.Type, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(x => new RemarkSubTypeOption(x.Parts!.Value.SubType, x.Item.Label)).ToList(), StringComparer.Ordinal);
        return types
            .Where(t => t.Code.Length <= DiaryRules.MaxTypeCodeLength && !t.Code.Contains('.'))
            .Select(t => new RemarkTypeOption(t.Code, t.Label, byType.GetValueOrDefault(t.Code) ?? new List<RemarkSubTypeOption>()))
            .ToList();
    }

    public static bool IsListed(IEnumerable<RemarkTypeOption> catalogue, string? type, string? subType)
        => type is not null && subType is not null
           && catalogue.Any(t => t.Code == type && t.SubTypes.Any(s => s.Code == subType));
}
