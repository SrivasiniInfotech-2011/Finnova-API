using Finnova.Models.Domain.Enums;

namespace Finnova.Service.CollectorMaster;

public sealed class DebtCollectorMasterOptions
{
    public const string SectionName = "DebtCollection:Master";

    /// <summary>One scope style for all collectors (Assumption A2). Default: branch-wise.</summary>
    public DebtCollectorScopeMode ScopeMode { get; set; } = DebtCollectorScopeMode.LobBranch;
}
