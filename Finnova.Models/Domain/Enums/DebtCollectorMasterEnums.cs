namespace Finnova.Models.Domain.Enums;

public enum DebtCollectorType { Employee = 0, ThirdParty = 1 }

/// <summary>How collectors are scoped. One mode applies to the whole company (FRS 7.4.3).</summary>
public enum DebtCollectorScopeMode { Company = 0, Lob = 1, Branch = 2, LobBranch = 3 }

public enum DebtCollectorAuditAction { Create = 0, Update = 1, Activate = 2, Deactivate = 3 }
