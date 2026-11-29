[CmdletBinding()]
param(
    [string]$Server = 'DESKTOP-NA7T2EQ',
    [string]$Database = 'Finnova',
    [string]$Project = 'Finnova.Repository/Finnova.Repository.csproj',
    [string]$StartupProject = 'Finnova.AccountsService/Finnova.AccountsService.csproj',
    [switch]$ConfirmApply,
    [switch]$BackupConfirmed
)

# Safe, rerunnable deployment for the approved receipt/challan range.
# This script is intentionally not executed by the repair workflow.
# It uses Windows Integrated Security and refuses any target other than the confirmed database.
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$ExpectedServer = 'DESKTOP-NA7T2EQ'
$ExpectedDatabase = 'Finnova'
$BaselineMigration = '20261122160000_AddCustomerOnboarding'
$TargetMigration = '20261126164326_AddChallanFeatureSchema'
$DeferredMigration = '20261126183347_AddDeferredReceiptAuthorizationAndAppropriation'
$RequiredHistory = @(
    '20261122141520_SeedTamilNaduReferenceLocations',
    '20261122150000_AddApplicationRoles',
    '20261122160000_AddCustomerOnboarding'
)
$SafeRange = @(
    '20261123171512_AddReceiptProcessing',
    '20261126144343_AddChallanRuleSetDepositBankMapping',
    '20261126144421_AddChallanProcessingPayInSlip',
    '20261126164326_AddChallanFeatureSchema'
)
$AllowedHistory = @($RequiredHistory + $SafeRange)
$TargetTables = @(
    'loan_accounts',
    'fa_bank_accounts',
    'receipts',
    'receipt_add_less',
    'receipt_audit_entries',
    'receipt_bank_transfer_details',
    'receipt_cash_denominations',
    'receipt_cheque_details',
    'receipt_lines',
    'challan_rule_sets',
    'challan_rule_set_audit_entries',
    'challan_rule_set_idempotencies',
    'challan_rule_set_drawee_bank_rows',
    'challans',
    'challan_audit_entries',
    'challan_generation_idempotencies',
    'challan_receipts',
    'challan_routing_snapshots'
)

$ExpectedColumns = @{
    loan_accounts = @('Id','AccountNumber','AccountName','Type','Status','Balance','Currency','BranchCode','OpenedAt','ClosedAt','CreatedAt','UpdatedAt','ApplicationId','CustomerId','LineOfBusinessId','BranchId','ProductCode','SchemeCode','CustomerNameSnapshot','CreationNotes','KycStatus','KycFlagged','KycSource','KycCheckedAtUtc','KycVerificationSessionId','KycPanValidation','KycPanNameMatch','KycAadhaarValidation','KycAadhaarAddressMatch','KycProviderReference','RowVersion')
    fa_bank_accounts = @('Id','BankName','BankBranch','AccountNumber','MicrCode','GlCode','SlCode','IsActive','CreatedAt','UpdatedAt')
    receipts = @('Id','ClientRequestId','DocNo','SequenceNumber','EntryMode','ReceiptType','Status','AuthorizationDecision','PostingStatus','IsCancelled','IsBounced','IsChallaned','ChallanId','AuthorizationRuleId','AuthorizationRuleVersion','AuthorizationRequired','AuthorizationActorId','AuthorizationActorDisplay','AuthorizationAtUtc','AuthorizationReason','RejectionReason','PostingRequestId','PostingSchemaVersion','PostingPayloadHash','CanonicalJournalId','PostingFailureCode','PostingFailureMessageSafe','PostingRecoveryReference','PostingUpdatedAtUtc','PrintingUnlockedAtUtc','DocDate','ValueDate','LineOfBusinessId','LineOfBusinessName','BranchId','BranchCode','BranchName','MarketingOfficerUserId','MarketingOfficerName','Mode','ReceiptFrom','GlBased','TrRefNo','CustomerId','CustomerCode','CustomerName','CompanyId','CurrencyCode','DocAmount','AmountInWords','AuthorizedBy','AuthorizedAtUtc','CreatedBy','CreatedAtUtc','UpdatedAtUtc','RowVersion')
    receipt_add_less = @('Id','ReceiptId','LineNo','LoanAccountId','AccountNumber','VehicleOrMachineNo','Kind','AccountDescription','GlAccountId','GlAccountCode','SlAccountCode','Amount','Remarks')
    receipt_audit_entries = @('Id','ReceiptId','Action','DocNo','SequenceNumber','Actor','CorrelationId','ChangeSummary','OccurredAtUtc')
    receipt_bank_transfer_details = @('Id','ReceiptId','FaBankAccountId','BankName','AccountNo','MicrCode','BankBranch','GlCode','SlAccountCode')
    receipt_cash_denominations = @('Id','ReceiptId','Kind','FaceValue','Count','Amount')
    receipt_cheque_details = @('Id','ReceiptId','InstrumentNo','InstrumentDate','DraweeBankId','DraweeBankCode','DraweeBankName','DraweeBranchId','DraweePlaceName','PaymentGatewayRefNo','AckNo')
    receipt_lines = @('Id','ReceiptId','LineNo','LoanAccountId','PrimeAccountNo','SubAccountNo','AccountDescription','ComponentCode','CreditGlAccountId','CreditGlCode','SlAccountCode','Amount')
    challan_rule_sets = @('Id','LineOfBusinessId','BranchId','DepositBankCode','DepositBankAccountId','DepositBankNameSnapshot','AccountNumberSnapshot','DepositBankBranchSnapshot','MicrCodeSnapshot','GlCodeSnapshot','SlCodeSnapshot','Lifecycle','EffectiveFrom','EffectiveTo','RunningRuleVersion','RowVersion','CreatedAtUtc','UpdatedAtUtc')
    challan_rule_set_audit_entries = @('Id','ChallanRuleSetId','MappingRowId','Operation','BeforeSnapshot','AfterSnapshot','ChangedBy','ChangedAtUtc','RuleVersion')
    challan_rule_set_idempotencies = @('Id','Operation','Key','RequestFingerprint','ResultJson','CreatedAtUtc')
    challan_rule_set_drawee_bank_rows = @('Id','ChallanRuleSetId','DraweeBankKey','IsOthers','IsActive','CreatedAtUtc','UpdatedAtUtc')
    challans = @('Id','ChallanNumber','LineOfBusinessId','BranchId','DepositBankId','DepositBankNameSnapshot','ChallanDate','TotalAmountInr','SelectedReceiptCount','Status','PostingStatus','JveRequestId','JournalId','PostingFailureCode','PostingFailureMessage','CreatedByUserId','CreatedAtUtc','UpdatedAtUtc','RowVersion','JveSubmissionClaimExpiresAtUtc','JveSubmissionClaimId')
    challan_audit_entries = @('Id','ChallanId','ReceiptId','EventType','ActorId','CorrelationId','OccurredAtUtc','SafeDetailsJson')
    challan_generation_idempotencies = @('Id','Operation','Key','Fingerprint','ChallanId','CreatedAtUtc')
    challan_receipts = @('Id','ChallanId','ReceiptId','AmountInr','InstrumentDate','ReceiptNumberSnapshot','EntityCustomerCodeSnapshot','EntityCustomerNameSnapshot','DraweeBankSnapshot','LocationSnapshot')
    challan_routing_snapshots = @('Id','ChallanReceiptId','RuleSetId','RuleVersion','MatchedDraweeBankKey','UsedOthers','DepositBankAccountId','DepositBankCode','DepositBankName','AccountNumberSnapshot','DraweeBankClearingGlReference','ResolvedAtUtc','CorrelationId','DepositBankBranch','GlCode','MicrCode','SlCode')
}

$ExpectedPrimaryKeys = @(
    'PK_loan_accounts','PK_fa_bank_accounts','PK_receipts','PK_receipt_add_less','PK_receipt_audit_entries','PK_receipt_bank_transfer_details','PK_receipt_cash_denominations','PK_receipt_cheque_details','PK_receipt_lines','PK_challan_rule_sets','PK_challan_rule_set_audit_entries','PK_challan_rule_set_idempotencies','PK_challan_rule_set_drawee_bank_rows','PK_challans','PK_challan_audit_entries','PK_challan_generation_idempotencies','PK_challan_receipts','PK_challan_routing_snapshots'
)
$ExpectedIndexes = @(
    'IX_loan_accounts_AccountNumber','IX_loan_accounts_ApplicationId','IX_loan_accounts_CustomerId','IX_loan_accounts_LineOfBusinessId','IX_loan_accounts_BranchId','IX_loan_accounts_ProductCode','IX_loan_accounts_SchemeCode','IX_loan_accounts_KycFlagged_KycStatus',
    'IX_fa_bank_accounts_BankName_AccountNumber','IX_receipts_ClientRequestId','IX_receipts_CustomerId','IX_receipts_PostingRequestId','IX_receipts_ReceiptType_DocNo','IX_receipts_BranchId_DocDate','IX_receipts_CustomerCode','IX_receipts_DocDate_CreatedAtUtc',
    'IX_receipt_add_less_ReceiptId_LineNo','IX_receipt_add_less_LoanAccountId','IX_receipt_audit_entries_ReceiptId_OccurredAtUtc','IX_receipt_bank_transfer_details_ReceiptId','IX_receipt_cash_denominations_ReceiptId_Kind_FaceValue','IX_receipt_cheque_details_ReceiptId','IX_receipt_lines_ReceiptId_LineNo','IX_receipt_lines_LoanAccountId',
    'IX_challan_rule_sets_LineOfBusinessId_BranchId_DepositBankCode','IX_challan_rule_set_audit_entries_ChallanRuleSetId_ChangedAtUtc_Id','IX_challan_rule_set_idempotencies_Operation_Key','IX_challan_rule_set_drawee_bank_rows_ChallanRuleSetId_DraweeBankKey_IsActive',
    'IX_challans_ChallanNumber','IX_challan_audit_entries_ChallanId_OccurredAtUtc_Id','IX_challan_generation_idempotencies_Operation_Key','IX_challan_receipts_ChallanId','IX_challan_receipts_ReceiptId','IX_challan_routing_snapshots_ChallanReceiptId'
)
$ExpectedForeignKeys = @(
    'FK_receipts_Customers_CustomerId|receipts|Customers',
    'FK_receipt_add_less_receipts_ReceiptId|receipt_add_less|receipts',
    'FK_receipt_add_less_loan_accounts_LoanAccountId|receipt_add_less|loan_accounts',
    'FK_receipt_bank_transfer_details_receipts_ReceiptId|receipt_bank_transfer_details|receipts',
    'FK_receipt_cash_denominations_receipts_ReceiptId|receipt_cash_denominations|receipts',
    'FK_receipt_cheque_details_receipts_ReceiptId|receipt_cheque_details|receipts',
    'FK_receipt_lines_receipts_ReceiptId|receipt_lines|receipts',
    'FK_receipt_lines_loan_accounts_LoanAccountId|receipt_lines|loan_accounts',
    'FK_challan_rule_set_drawee_bank_rows_challan_rule_sets_ChallanRuleSetId|challan_rule_set_drawee_bank_rows|challan_rule_sets',
    'FK_challan_receipts_challans_ChallanId|challan_receipts|challans',
    'FK_challan_routing_snapshots_challan_receipts_ChallanReceiptId|challan_routing_snapshots|challan_receipts'
)

function Invoke-SqlText {
    param([Parameter(Mandatory)][string]$Query)
    $args = @('-S', $Server, '-d', $Database, '-E', '-b', '-W', '-h', '-1', '-s', '|', '-Q', $Query)
    $output = @(& sqlcmd.exe @args 2>&1)
    if ($LASTEXITCODE -ne 0) {
        throw "sqlcmd failed for $Server/$Database. Output: $($output -join [Environment]::NewLine)"
    }
    return @($output | ForEach-Object { $_.ToString().Trim() } | Where-Object { $_ -ne '' })
}

function Assert-EqualSet {
    param(
        [Parameter(Mandatory)][string]$Name,
        [Parameter(Mandatory)][string[]]$Expected,
        [Parameter(Mandatory)][string[]]$Actual
    )
    $missing = @($Expected | Where-Object { $_ -notin $Actual })
    $unexpected = @($Actual | Where-Object { $_ -notin $Expected })
    if ($missing.Count -or $unexpected.Count) {
        throw "$Name mismatch. Missing: [$($missing -join ', ')]. Unexpected: [$($unexpected -join ', ')]"
    }
}

function Get-SchemaSnapshot {
    $query = @'
SET NOCOUNT ON;
SELECT 'IDENTITY|' + @@SERVERNAME + '|' + DB_NAME();
SELECT 'HISTORY|' + MigrationId
FROM dbo.__EFMigrationsHistory
ORDER BY MigrationId;
SELECT 'TABLE|' + t.name + '|' + CONVERT(varchar(30), SUM(p.rows))
FROM sys.tables AS t
JOIN sys.schemas AS s ON s.schema_id = t.schema_id
JOIN sys.partitions AS p ON p.object_id = t.object_id AND p.index_id IN (0, 1)
WHERE s.name = 'dbo'
GROUP BY t.name;
SELECT 'COLUMN|' + t.name + '|' + c.name
FROM sys.tables AS t
JOIN sys.schemas AS s ON s.schema_id = t.schema_id
JOIN sys.columns AS c ON c.object_id = t.object_id
WHERE s.name = 'dbo';
SELECT 'PK|' + i.name + '|' + t.name
FROM sys.tables AS t
JOIN sys.schemas AS s ON s.schema_id = t.schema_id
JOIN sys.indexes AS i ON i.object_id = t.object_id AND i.is_primary_key = 1
WHERE s.name = 'dbo';
SELECT 'INDEX|' + i.name + '|' + t.name
FROM sys.tables AS t
JOIN sys.schemas AS s ON s.schema_id = t.schema_id
JOIN sys.indexes AS i ON i.object_id = t.object_id
WHERE s.name = 'dbo' AND i.is_primary_key = 0 AND i.is_hypothetical = 0 AND i.name IS NOT NULL;
SELECT 'FK|' + fk.name + '|' + pt.name + '|' + rt.name
FROM sys.foreign_keys AS fk
JOIN sys.tables AS pt ON pt.object_id = fk.parent_object_id
JOIN sys.tables AS rt ON rt.object_id = fk.referenced_object_id
JOIN sys.schemas AS ps ON ps.schema_id = pt.schema_id
JOIN sys.schemas AS rs ON rs.schema_id = rt.schema_id
WHERE ps.name = 'dbo' AND rs.name = 'dbo'
  AND (pt.name IN ('loan_accounts','fa_bank_accounts','receipts','receipt_add_less','receipt_audit_entries','receipt_bank_transfer_details','receipt_cash_denominations','receipt_cheque_details','receipt_lines','challan_rule_sets','challan_rule_set_audit_entries','challan_rule_set_idempotencies','challan_rule_set_drawee_bank_rows','challans','challan_audit_entries','challan_generation_idempotencies','challan_receipts','challan_routing_snapshots')
       OR rt.name IN ('loan_accounts','fa_bank_accounts','receipts','receipt_add_less','receipt_audit_entries','receipt_bank_transfer_details','receipt_cash_denominations','receipt_cheque_details','receipt_lines','challan_rule_sets','challan_rule_set_audit_entries','challan_rule_set_idempotencies','challan_rule_set_drawee_bank_rows','challans','challan_audit_entries','challan_generation_idempotencies','challan_receipts','challan_routing_snapshots'));
SELECT 'CHECK|' + cc.name + '|' + t.name
FROM sys.check_constraints AS cc
JOIN sys.tables AS t ON t.object_id = cc.parent_object_id
WHERE t.name = 'receipts';
'@
    $lines = Invoke-SqlText -Query $query
    $snapshot = [ordered]@{ Identity = $null; History = @(); Tables = @{}; Columns = @(); PKs = @(); Indexes = @(); FKs = @(); Checks = @() }
    foreach ($line in $lines) {
        $parts = $line -split '\|', 4
        switch ($parts[0]) {
            'IDENTITY' { $snapshot.Identity = $line.Substring(9); break }
            'HISTORY' { $snapshot.History += $parts[1]; break }
            'TABLE' { $snapshot.Tables[$parts[1]] = [long]$parts[2]; break }
            'COLUMN' { $snapshot.Columns += "$($parts[1]).$($parts[2])"; break }
            'PK' { $snapshot.PKs += "$($parts[1])|$($parts[2])"; break }
            'INDEX' { $snapshot.Indexes += "$($parts[1])|$($parts[2])"; break }
            'FK' { $snapshot.FKs += "$($parts[1])|$($parts[2])|$($parts[3])"; break }
            'CHECK' { $snapshot.Checks += "$($parts[1])|$($parts[2])"; break }
        }
    }
    return $snapshot
}

function Assert-TargetIdentity {
    param([Parameter(Mandatory)]$Snapshot)
    if ($Snapshot.Identity -ne "$ExpectedServer|$ExpectedDatabase") {
        throw "Connected target '$($Snapshot.Identity)' does not equal '$ExpectedServer|$ExpectedDatabase'."
    }
}

function Assert-BasePrerequisites {
    param([Parameter(Mandatory)]$Snapshot)
    foreach ($table in @('Customers','user_accounts','app_roles','user_account_roles')) {
        if (-not $Snapshot.Tables.Contains($table)) { throw "Required prerequisite table dbo.$table is absent." }
    }
}

function Assert-TargetSchema {
    param([Parameter(Mandatory)]$Snapshot)
    Assert-EqualSet -Name 'receipt/challan target tables' -Expected $TargetTables -Actual @($TargetTables | Where-Object { $Snapshot.Tables.Contains($_) })
    $expectedColumns = @()
    foreach ($table in $TargetTables) { foreach ($column in $ExpectedColumns[$table]) { $expectedColumns += "$table.$column" } }
    $actualColumns = @($Snapshot.Columns | Where-Object { $_.Split('.')[0] -in $TargetTables })
    foreach ($item in $expectedColumns) { if ($item -notin $actualColumns) { throw "Expected column dbo.$item is absent." } }
    Assert-EqualSet -Name 'target primary keys' -Expected @($ExpectedPrimaryKeys | ForEach-Object { "$_|$($_ -replace '^PK_', '')" }) -Actual @($Snapshot.PKs | Where-Object { $_.Split('|')[1] -in $TargetTables })
    Assert-EqualSet -Name 'target non-PK indexes' -Expected $ExpectedIndexes -Actual @($Snapshot.Indexes | Where-Object { $_.Split('|')[1] -in $TargetTables } | ForEach-Object { $_.Split('|')[0] })
    $actualFks = @($Snapshot.FKs | ForEach-Object { $_ })
    Assert-EqualSet -Name 'target foreign keys' -Expected $ExpectedForeignKeys -Actual $actualFks
    if ('CK_receipts_doc_amount|receipts' -notin $Snapshot.Checks) { throw 'Expected receipts amount check constraint is absent.' }
}

function Assert-NoForbiddenDeferredObjects {
    param([Parameter(Mandatory)]$Snapshot)
    $forbiddenTables = @('receipt_authorizations','receipt_appropriations','receipt_authorization_audit_entries','receipt_appropriation_audit_entries')
    $present = @($forbiddenTables | Where-Object { $Snapshot.Tables.Contains($_) })
    if ($present.Count) { throw "Deferred receipt authorization/appropriation tables exist: $($present -join ', ')." }
    if ($Snapshot.History -contains $DeferredMigration) { throw "Deferred migration $DeferredMigration is already applied." }
}

function Assert-HistoryStage {
    param([Parameter(Mandatory)]$Snapshot)
    foreach ($migration in $RequiredHistory) {
        if ($migration -notin $Snapshot.History) { throw "Required applied migration is absent: $migration" }
    }
    $unexpectedFuture = @($Snapshot.History | Where-Object { $_ -notin $AllowedHistory -and $_ -gt $BaselineMigration })
    if ($unexpectedFuture.Count) { throw "Unexpected migration history after the approved baseline: $($unexpectedFuture -join ', ')." }
    Assert-NoForbiddenDeferredObjects -Snapshot $Snapshot

    $safeApplied = @($SafeRange | Where-Object { $_ -in $Snapshot.History })
    $targetPresent = @($TargetTables | Where-Object { $Snapshot.Tables.Contains($_) })
    if ($safeApplied.Count -eq 0 -and $targetPresent.Count -eq 0) {
        if ($Snapshot.History[-1] -ne $BaselineMigration) { throw "Expected current migration head $BaselineMigration, found $($Snapshot.History[-1])." }
        return 'BASELINE'
    }
    if ($safeApplied.Count -eq $SafeRange.Count -and $targetPresent.Count -eq $TargetTables.Count) {
        if ($Snapshot.History[-1] -ne $TargetMigration) { throw "Expected repaired migration head $TargetMigration, found $($Snapshot.History[-1])." }
        Assert-TargetSchema -Snapshot $Snapshot
        return 'COMPLETE'
    }
    throw 'Refusing partial or inconsistent repair state: migration history and target schema are not both at the baseline or complete safe head.'
}

function Get-RowCounts {
    param([Parameter(Mandatory)]$Snapshot)
    return $Snapshot.Tables.Clone()
}

function Assert-CountsPreserved {
    param([Parameter(Mandatory)]$Before, [Parameter(Mandatory)]$After)
    foreach ($table in $Before.Keys) {
        if (-not $After.Contains($table)) { throw "Table dbo.$table disappeared during deployment." }
        if ([long]$After[$table] -ne [long]$Before[$table]) {
            throw "Row count changed for dbo.${table}: before=$($Before[$table]), after=$($After[$table])."
        }
    }
    foreach ($table in $TargetTables) {
        if ($After.Contains($table) -and [long]$After[$table] -ne 0) { throw "New target table dbo.$table is not empty after deployment." }
    }
}

function Assert-SqlSafety {
    $scriptPath = Join-Path ([System.IO.Path]::GetTempPath()) ("finnova-receipt-range-{0}.sql" -f ([guid]::NewGuid()))
    try {
        $arguments = @('ef','migrations','script',$BaselineMigration,$TargetMigration,'--project',$Project,'--startup-project',$StartupProject,'--no-build','--no-transactions')
        $sql = @(& dotnet @arguments 2>&1)
        if ($LASTEXITCODE -ne 0) { throw "EF SQL generation failed: $($sql -join [Environment]::NewLine)" }
        $sqlText = $sql -join [Environment]::NewLine
        [System.IO.File]::WriteAllText($scriptPath, $sqlText)
        $forbidden = '(?im)\b(DROP\s+TABLE|DROP\s+INDEX|DROP\s+COLUMN|DROP\s+DATABASE|TRUNCATE\s+TABLE|DELETE\s+FROM|UPDATE\s+\[)'
        if ($sqlText -match $forbidden) { throw 'Generated forward SQL contains a forbidden destructive/data-changing operation.' }
        foreach ($table in $TargetTables) {
            $count = ([regex]::Matches($sqlText, "(?im)CREATE\s+TABLE\s+(?:\[dbo\]\.\s*)?\[?$([regex]::Escape($table))\]?\s*(?:\(|$)")).Count
            if ($count -ne 1) { throw "Generated SQL must create dbo.$table exactly once; found $count occurrences." }
        }
        if ($sqlText -match [regex]::Escape($DeferredMigration) -or $sqlText -match '(?i)receipt_authoriz|receipt_appropriat') {
            throw 'Generated SQL contains the deferred receipt authorization/appropriation range.'
        }
        Write-Host "SQL safety checks passed: no destructive operations, one CREATE TABLE per target, and no deferred objects."
    }
    finally {
        if (Test-Path -LiteralPath $scriptPath) { Remove-Item -LiteralPath $scriptPath -Force }
    }
}

if ($Server -cne $ExpectedServer -or $Database -cne $ExpectedDatabase) { throw "Refusing non-confirmed target. Use exactly $ExpectedServer / $ExpectedDatabase." }
if (-not $ConfirmApply) { throw 'Preflight-only by default. Re-run with -ConfirmApply after reviewing the output.' }
if (-not $BackupConfirmed) { throw 'Take and verify a current SQL Server backup, then re-run with -BackupConfirmed.' }

Write-Host "Target preflight: $Server / $Database"
$before = Get-SchemaSnapshot
Assert-TargetIdentity -Snapshot $before
Assert-BasePrerequisites -Snapshot $before
$stage = Assert-HistoryStage -Snapshot $before
$beforeCounts = Get-RowCounts -Snapshot $before

if ($stage -eq 'BASELINE') {
    Assert-SqlSafety
    Write-Host "Applying only the approved safe range through $TargetMigration."
    $connection = "Data Source=$Server;Initial Catalog=$Database;Integrated Security=True;Persist Security Info=False;TrustServerCertificate=True;"
    $efArguments = @('ef','database','update',$TargetMigration,'--project',$Project,'--startup-project',$StartupProject,'--connection',$connection,'--no-build')
    & dotnet @efArguments
    if ($LASTEXITCODE -ne 0) {
        throw "EF database update failed. SQL Server/EF migration transactions should have rolled back the failing migration; inspect history and schema before any retry. No automatic destructive rollback is attempted."
    }
}
else {
    Write-Host "Safe range is already complete; no EF update is required."
}

$after = Get-SchemaSnapshot
Assert-TargetIdentity -Snapshot $after
Assert-NoForbiddenDeferredObjects -Snapshot $after
if ($after.History[-1] -ne $TargetMigration) { throw "Postflight head is '$($after.History[-1])', expected '$TargetMigration'." }
foreach ($migration in $SafeRange) { if ($migration -notin $after.History) { throw "Postflight migration is absent: $migration" } }
Assert-TargetSchema -Snapshot $after
Assert-CountsPreserved -Before $beforeCounts -After $after

Write-Host 'Postflight passed: target identity, safe history, schema, keys, indexes, foreign keys, deferred exclusion, and row counts are verified.'
Write-Host 'Expected FK policy confirmed: no receipt/challan cross-FKs, no fa_bank_accounts FK, no loan-account origination FKs.'
Write-Host 'The deferred authorization/appropriation migration remains unapplied.'
Write-Host 'Failure policy: do not issue DROP, DELETE, TRUNCATE, rollback, reset, or manual history-row commands; reconcile any partial state before retrying.'
