namespace Finnova.Models.Domain.Enums;

public enum ReportFrequency { Daily = 0, Weekly = 1, Fortnightly = 2, Monthly = 3, Quarterly = 4, Annually = 5 }

[Flags]
public enum ReportFormats { None = 0, Excel = 1, Pdf = 2, Csv = 4 }

/// <summary>Resolved at run time in Asia/Kolkata (Assumption A22).</summary>
public enum ReportDatePreset { Today = 0, Yesterday = 1, MonthToDate = 2, PreviousMonth = 3, FinancialYearToDate = 4 }

public enum ReportRunStatus { Running = 0, Succeeded = 1, Failed = 2 }

public enum ReportRunTrigger { Scheduler = 0, Manual = 1 }
