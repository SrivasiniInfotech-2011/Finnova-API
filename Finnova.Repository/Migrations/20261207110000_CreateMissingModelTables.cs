using Finnova.Repository.Context;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finnova.Repository.Migrations
{
    /// <summary>
    /// Creates tables that exist in the model snapshot but were never created by an earlier
    /// migration. The SQL is the EF-generated script for the current model; the snapshot is
    /// already correct, so no designer file is needed.
    /// </summary>
    [DbContext(typeof(FinnovaDbContext))]
    [Migration("20261207110000_CreateMissingModelTables")]
    public partial class CreateMissingModelTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TABLE [account_audit_entries] (
                    [Id] uniqueidentifier NOT NULL,
                    [AccountId] uniqueidentifier NULL,
                    [RequestId] uniqueidentifier NULL,
                    [Action] nvarchar(40) NOT NULL,
                    [Source] nvarchar(10) NOT NULL,
                    [Actor] nvarchar(200) NOT NULL,
                    [CorrelationId] nvarchar(64) NOT NULL,
                    [ChangeSummary] nvarchar(1000) NOT NULL,
                    [OccurredAtUtc] datetime2 NOT NULL,
                    CONSTRAINT [PK_account_audit_entries] PRIMARY KEY ([Id])
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [account_creation_requests] (
                    [Id] uniqueidentifier NOT NULL,
                    [ApplicationId] uniqueidentifier NOT NULL,
                    [ApplicationNumber] nvarchar(50) NOT NULL,
                    [CorrelationId] nvarchar(64) NOT NULL,
                    [InitiatedByUserId] uniqueidentifier NULL,
                    [Status] nvarchar(20) NOT NULL,
                    [AttemptCount] int NOT NULL,
                    [NextAttemptAtUtc] datetime2 NULL,
                    [ClaimedBy] nvarchar(100) NULL,
                    [LeaseExpiresAtUtc] datetime2 NULL,
                    [FailureReason] nvarchar(100) NULL,
                    [CreatedAtUtc] datetime2 NOT NULL,
                    [UpdatedAtUtc] datetime2 NOT NULL,
                    [CompletedAtUtc] datetime2 NULL,
                    CONSTRAINT [PK_account_creation_requests] PRIMARY KEY ([Id]),
                    CONSTRAINT [CK_acr_attempts] CHECK ([AttemptCount] >= 0 AND [AttemptCount] <= 10),
                    CONSTRAINT [CK_acr_retry_time] CHECK ([Status] <> 'Retry' OR [NextAttemptAtUtc] IS NOT NULL)
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [application_schedules] (
                    [Id] uniqueidentifier NOT NULL,
                    [ApplicationId] uniqueidentifier NOT NULL,
                    [IsFinalized] bit NOT NULL,
                    [GeneratedAtUtc] datetime2 NOT NULL,
                    [FinanceAmount] decimal(18,2) NOT NULL,
                    [IrrPercent] decimal(9,4) NOT NULL,
                    [Tenure] int NOT NULL,
                    [RepaymentFrequency] nvarchar(20) NOT NULL,
                    [DisbursementDate] date NOT NULL,
                    [PeriodicInterestRate] decimal(18,12) NOT NULL,
                    [EmiAmount] decimal(18,2) NOT NULL,
                    [TotalInstallmentAmount] decimal(18,2) NOT NULL,
                    [TotalInterestAmount] decimal(18,2) NOT NULL,
                    [TotalPrincipalAmount] decimal(18,2) NOT NULL,
                    CONSTRAINT [PK_application_schedules] PRIMARY KEY ([Id])
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [application_status_audit_entries] (
                    [Id] uniqueidentifier NOT NULL,
                    [ApplicationId] uniqueidentifier NOT NULL,
                    [FromStatus] nvarchar(20) NOT NULL,
                    [ToStatus] nvarchar(20) NOT NULL,
                    [ChangedBy] nvarchar(200) NOT NULL,
                    [ChangedAtUtc] datetime2 NOT NULL,
                    CONSTRAINT [PK_application_status_audit_entries] PRIMARY KEY ([Id])
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [applications] (
                    [Id] uniqueidentifier NOT NULL,
                    [ApplicationNumber] nvarchar(40) NOT NULL,
                    [LineOfBusinessId] uniqueidentifier NOT NULL,
                    [CustomerId] uniqueidentifier NOT NULL,
                    [BranchId] uniqueidentifier NOT NULL,
                    [ProductCode] nvarchar(50) NOT NULL,
                    [SchemeCode] nvarchar(50) NOT NULL,
                    [FinanceAmount] decimal(18,2) NOT NULL,
                    [IrrPercent] decimal(9,4) NOT NULL,
                    [Tenure] int NOT NULL,
                    [RepaymentFrequency] nvarchar(20) NOT NULL,
                    [DisbursementDate] date NOT NULL,
                    [ProcessingCharges] decimal(18,2) NOT NULL,
                    [Status] nvarchar(20) NOT NULL,
                    [CreatedAtUtc] datetime2 NOT NULL,
                    [UpdatedAtUtc] datetime2 NOT NULL,
                    [Version] rowversion NOT NULL,
                    CONSTRAINT [PK_applications] PRIMARY KEY ([Id])
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [CustomerAuditEntries] (
                    [Id] uniqueidentifier NOT NULL,
                    [CustomerId] uniqueidentifier NOT NULL,
                    [Action] nvarchar(40) NOT NULL,
                    [ActorId] nvarchar(100) NOT NULL,
                    [ChangedFieldsJson] nvarchar(max) NOT NULL,
                    [CreatedAtUtc] datetime2 NOT NULL,
                    CONSTRAINT [PK_CustomerAuditEntries] PRIMARY KEY ([Id])
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [demand_audit_entries] (
                    [Id] uniqueidentifier NOT NULL,
                    [DemandRunId] uniqueidentifier NULL,
                    [RevisionNumber] int NULL,
                    [BranchId] uniqueidentifier NULL,
                    [DemandBatchId] uniqueidentifier NULL,
                    [Scope] nvarchar(512) NOT NULL,
                    [ActorId] nvarchar(200) NOT NULL,
                    [Source] nvarchar(20) NOT NULL,
                    [CorrelationId] nvarchar(100) NOT NULL,
                    [PreviousStatus] nvarchar(max) NULL,
                    [NewStatus] nvarchar(max) NULL,
                    [OccurredAtUtc] datetime2 NOT NULL,
                    [OutcomeCode] nvarchar(100) NOT NULL,
                    [SafeReferences] nvarchar(2000) NOT NULL,
                    CONSTRAINT [PK_demand_audit_entries] PRIMARY KEY ([Id])
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [demand_failures] (
                    [Id] uniqueidentifier NOT NULL,
                    [DemandRunId] uniqueidentifier NULL,
                    [DemandBatchId] uniqueidentifier NULL,
                    [AccountId] uniqueidentifier NULL,
                    [FailureClass] nvarchar(30) NOT NULL,
                    [Code] nvarchar(100) NOT NULL,
                    [Message] nvarchar(1000) NOT NULL,
                    [Scope] nvarchar(512) NOT NULL,
                    [Component] nvarchar(max) NULL,
                    [CorrelationId] nvarchar(max) NOT NULL,
                    [CreatedAtUtc] datetime2 NOT NULL,
                    CONSTRAINT [PK_demand_failures] PRIMARY KEY ([Id])
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [demand_processing_leases] (
                    [Id] uniqueidentifier NOT NULL,
                    [LogicalScopeKey] nvarchar(512) NOT NULL,
                    [DemandRunId] uniqueidentifier NOT NULL,
                    [AcquiredAtUtc] datetime2 NOT NULL,
                    [ExpiresAtUtc] datetime2 NOT NULL,
                    [OwnerId] nvarchar(200) NOT NULL,
                    [Version] rowversion NOT NULL,
                    CONSTRAINT [PK_demand_processing_leases] PRIMARY KEY ([Id])
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [demand_runs] (
                    [Id] uniqueidentifier NOT NULL,
                    [LineOfBusinessId] uniqueidentifier NOT NULL,
                    [Frequency] nvarchar(40) NOT NULL,
                    [PeriodYear] int NOT NULL,
                    [PeriodMonth] int NOT NULL,
                    [BusinessTimezone] nvarchar(64) NOT NULL,
                    [LogicalScopeKey] nvarchar(512) NOT NULL,
                    [IdempotencyKey] nvarchar(max) NULL,
                    [PayloadFingerprint] nvarchar(128) NOT NULL,
                    [ProcessingCutoffReference] nvarchar(max) NULL,
                    [Status] nvarchar(40) NOT NULL,
                    [BillingStatus] nvarchar(40) NOT NULL,
                    [Source] nvarchar(20) NOT NULL,
                    [ActorId] nvarchar(200) NOT NULL,
                    [CorrelationId] nvarchar(100) NOT NULL,
                    [CurrentRevisionNumber] int NOT NULL,
                    [BillingStageRunId] uniqueidentifier NULL,
                    [BillingSnapshotId] uniqueidentifier NULL,
                    [DemandSnapshotId] uniqueidentifier NULL,
                    [RowCount] int NOT NULL,
                    [BatchCount] int NOT NULL,
                    [CurrentDueTotal] decimal(19,2) NOT NULL,
                    [ArrearsTotal] decimal(19,2) NOT NULL,
                    [OdiTotal] decimal(19,2) NOT NULL,
                    [OtherChargesTotal] decimal(19,2) NOT NULL,
                    [TotalCharges] decimal(19,2) NOT NULL,
                    [TotalDemand] decimal(19,2) NOT NULL,
                    [RequestedAtUtc] datetime2 NOT NULL,
                    [StartedAtUtc] datetime2 NULL,
                    [CompletedAtUtc] datetime2 NULL,
                    [FailedAtUtc] datetime2 NULL,
                    [Version] rowversion NOT NULL,
                    CONSTRAINT [PK_demand_runs] PRIMARY KEY ([Id])
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [JvPostingInboxes] (
                    [RequestId] uniqueidentifier NOT NULL,
                    [SourceSystem] nvarchar(max) NOT NULL,
                    [EventType] nvarchar(max) NULL,
                    [RuleKey] nvarchar(max) NULL,
                    [SchemaVersion] nvarchar(max) NOT NULL,
                    [CompanyId] uniqueidentifier NOT NULL,
                    [BranchId] uniqueidentifier NOT NULL,
                    [ValueDate] date NOT NULL,
                    [PostingDate] date NULL,
                    [CurrencyCode] nvarchar(max) NULL,
                    [Description] nvarchar(max) NULL,
                    [RawPayload] varbinary(max) NOT NULL,
                    [PayloadHash] varbinary(max) NOT NULL,
                    [InitiationMode] nvarchar(max) NOT NULL,
                    [InitiatingUserId] uniqueidentifier NULL,
                    [AutomationContext] nvarchar(max) NULL,
                    [Status] int NOT NULL,
                    [AttemptCount] int NOT NULL,
                    [NextRetryAtUtc] datetime2 NULL,
                    [WorkerId] nvarchar(max) NULL,
                    [ClaimedAtUtc] datetime2 NULL,
                    [LeaseExpiresAtUtc] datetime2 NULL,
                    [HeartbeatAtUtc] datetime2 NULL,
                    [JournalId] uniqueidentifier NULL,
                    [PostedAtUtc] datetime2 NULL,
                    [PostingUserId] uniqueidentifier NULL,
                    [RuleVersion] nvarchar(max) NULL,
                    [DebitTotal] decimal(18,2) NULL,
                    [CreditTotal] decimal(18,2) NULL,
                    [LastErrorCategory] nvarchar(max) NULL,
                    [LastErrorCode] nvarchar(max) NULL,
                    [LastErrorMessageSafe] nvarchar(max) NULL,
                    [CreatedAtUtc] datetime2 NOT NULL,
                    [UpdatedAtUtc] datetime2 NOT NULL,
                    [RowVersion] varbinary(max) NOT NULL,
                    CONSTRAINT [PK_JvPostingInboxes] PRIMARY KEY ([RequestId])
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [protected_document_references] (
                    [Id] uniqueidentifier NOT NULL,
                    [StorageKey] nvarchar(500) NOT NULL,
                    [ContentType] nvarchar(100) NOT NULL,
                    [SizeBytes] bigint NOT NULL,
                    [ContentHash] nvarchar(128) NOT NULL,
                    [CreatedUtc] datetime2 NOT NULL,
                    [RetentionUntilUtc] datetime2 NULL,
                    CONSTRAINT [PK_protected_document_references] PRIMARY KEY ([Id])
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [service_credentials] (
                    [ClientId] uniqueidentifier NOT NULL,
                    [SecretHash] nvarchar(400) NOT NULL,
                    [IsActive] bit NOT NULL,
                    [LastUsedAtUtc] datetime2 NULL,
                    CONSTRAINT [PK_service_credentials] PRIMARY KEY ([ClientId])
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [verification_sessions] (
                    [Id] uniqueidentifier NOT NULL,
                    [CorrelationId] nvarchar(100) NOT NULL,
                    [WorkflowType] int NOT NULL,
                    [InputMode] int NOT NULL,
                    [ActorReference] nvarchar(200) NOT NULL,
                    [CreatedUtc] datetime2 NOT NULL,
                    [RequestedOperationsJson] nvarchar(1000) NOT NULL,
                    CONSTRAINT [PK_verification_sessions] PRIMARY KEY ([Id])
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [application_installments] (
                    [Id] uniqueidentifier NOT NULL,
                    [ScheduleId] uniqueidentifier NOT NULL,
                    [InstallmentNumber] int NOT NULL,
                    [DueDate] date NOT NULL,
                    [OpeningBalance] decimal(18,2) NOT NULL,
                    [InterestPortion] decimal(18,2) NOT NULL,
                    [PrincipalPortion] decimal(18,2) NOT NULL,
                    [InstallmentAmount] decimal(18,2) NOT NULL,
                    [ClosingBalance] decimal(18,2) NOT NULL,
                    CONSTRAINT [PK_application_installments] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_application_installments_application_schedules_ScheduleId] FOREIGN KEY ([ScheduleId]) REFERENCES [application_schedules] ([Id]) ON DELETE NO ACTION
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [CustomerAddresses] (
                    [Id] uniqueidentifier NOT NULL,
                    [CustomerId] uniqueidentifier NOT NULL,
                    [AddressType] nvarchar(20) NOT NULL,
                    [HouseNumber] nvarchar(300) NULL,
                    [BlockNumber] nvarchar(300) NULL,
                    [PostalCode] nvarchar(6) NULL,
                    [City] nvarchar(300) NULL,
                    [State] nvarchar(300) NULL,
                    [Country] nvarchar(300) NULL,
                    [POBoxNumber] nvarchar(300) NULL,
                    [WayNumber] nvarchar(300) NULL,
                    [Telephone] nvarchar(300) NULL,
                    [ResidenceFaxNumber] nvarchar(300) NULL,
                    [Mobile] nvarchar(300) NULL,
                    [Email] nvarchar(300) NULL,
                    [Website] nvarchar(300) NULL,
                    [ContactPerson] nvarchar(300) NULL,
                    [ContactPersonPhoneNumber] nvarchar(300) NULL,
                    [ContactPersonFlatNumber] nvarchar(300) NULL,
                    [AreaSheik] nvarchar(300) NULL,
                    [LocationLandmark] nvarchar(300) NULL,
                    [CreatedAtUtc] datetime2 NOT NULL,
                    [UpdatedAtUtc] datetime2 NOT NULL,
                    CONSTRAINT [PK_CustomerAddresses] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_CustomerAddresses_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE CASCADE
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [CustomerBankAccounts] (
                    [Id] uniqueidentifier NOT NULL,
                    [CustomerId] uniqueidentifier NOT NULL,
                    [AccountTypeCode] nvarchar(50) NULL,
                    [AccountNumber] nvarchar(16) NOT NULL,
                    [BankCode] nvarchar(50) NULL,
                    [MICRCode] nvarchar(10) NULL,
                    [ClearingDate] date NULL,
                    [Address] nvarchar(300) NULL,
                    [ContractNumber] nvarchar(15) NULL,
                    [SubContractNumber] nvarchar(15) NULL,
                    [NormalizedDuplicateKey] nvarchar(400) NOT NULL,
                    [IsDefault] bit NOT NULL,
                    [CreatedAtUtc] datetime2 NOT NULL,
                    [UpdatedAtUtc] datetime2 NOT NULL,
                    CONSTRAINT [PK_CustomerBankAccounts] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_CustomerBankAccounts_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE CASCADE
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [CustomerDocumentReferences] (
                    [Id] uniqueidentifier NOT NULL,
                    [CustomerId] uniqueidentifier NOT NULL,
                    [ConstitutionCode] nvarchar(50) NOT NULL,
                    [DocumentDefinitionId] uniqueidentifier NOT NULL,
                    [DocumentCode] nvarchar(20) NOT NULL,
                    [DocumentCategory] nvarchar(100) NULL,
                    [DocumentDescription] nvarchar(500) NULL,
                    [IsMandatory] bit NOT NULL,
                    [IsImageRequired] bit NULL,
                    [Remarks] nvarchar(1000) NULL,
                    [IsCollected] bit NOT NULL,
                    [IsScanned] bit NOT NULL,
                    [Value] nvarchar(200) NULL,
                    [ValueSource] nvarchar(50) NULL,
                    [DmsReference] nvarchar(500) NULL,
                    [ViewMetadata] nvarchar(2000) NULL,
                    [CreatedAtUtc] datetime2 NOT NULL,
                    [UpdatedAtUtc] datetime2 NOT NULL,
                    CONSTRAINT [PK_CustomerDocumentReferences] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_CustomerDocumentReferences_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE CASCADE
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [CustomerFactoringSubLimits] (
                    [Id] uniqueidentifier NOT NULL,
                    [CustomerId] uniqueidentifier NOT NULL,
                    [FactoringApplicable] bit NOT NULL,
                    [FactoringTypeCode] nvarchar(50) NULL,
                    [Limit] decimal(18,2) NULL,
                    [Covenant] nvarchar(500) NULL,
                    [CovenantClause] nvarchar(1000) NULL,
                    [CutOffDate] date NULL,
                    [CreatedAtUtc] datetime2 NOT NULL,
                    [UpdatedAtUtc] datetime2 NOT NULL,
                    CONSTRAINT [PK_CustomerFactoringSubLimits] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_CustomerFactoringSubLimits_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE CASCADE
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [CustomerTrackEntries] (
                    [Id] uniqueidentifier NOT NULL,
                    [CustomerId] uniqueidentifier NOT NULL,
                    [LineOfBusinessCode] nvarchar(50) NULL,
                    [AccountNumber] nvarchar(16) NULL,
                    [TrackTypeCode] nvarchar(50) NOT NULL,
                    [TrackDate] date NOT NULL,
                    [Reason] nvarchar(500) NULL,
                    [ByLogin] nvarchar(100) NULL,
                    [ReleaseDate] date NULL,
                    [ReleasedBy] nvarchar(100) NULL,
                    [Status] nvarchar(30) NOT NULL,
                    [CreatedAtUtc] datetime2 NOT NULL,
                    [UpdatedAtUtc] datetime2 NOT NULL,
                    CONSTRAINT [PK_CustomerTrackEntries] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_CustomerTrackEntries_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE CASCADE
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [IndividualCustomerDetails] (
                    [Id] uniqueidentifier NOT NULL,
                    [CustomerId] uniqueidentifier NOT NULL,
                    [GenderCode] nvarchar(50) NULL,
                    [DateOfBirth] date NULL,
                    [SpouseName] nvarchar(150) NULL,
                    [Children] int NULL,
                    [TotalDependents] int NULL,
                    [WeddingAnniversaryDate] date NULL,
                    [HouseOrFlat] nvarchar(max) NULL,
                    [Own] bit NULL,
                    [CurrentMarketValue] decimal(18,2) NULL,
                    [RemainingLoanValue] decimal(18,2) NULL,
                    [TotalNetWorth] decimal(18,2) NULL,
                    [Qualification] nvarchar(150) NULL,
                    [Profession] nvarchar(150) NULL,
                    [IndiaIdentityType] nvarchar(50) NULL,
                    [IndiaIdentityReference] nvarchar(200) NULL,
                    [IdentityIssueDate] date NULL,
                    [IdentityExpiryDate] date NULL,
                    [CreatedAtUtc] datetime2 NOT NULL,
                    [UpdatedAtUtc] datetime2 NOT NULL,
                    CONSTRAINT [PK_IndividualCustomerDetails] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_IndividualCustomerDetails_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE CASCADE
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [NonIndividualCustomerDetails] (
                    [Id] uniqueidentifier NOT NULL,
                    [CustomerId] uniqueidentifier NOT NULL,
                    [PublicOrCloselyHeldCode] nvarchar(50) NULL,
                    [NumberOfDirectorsOrPartners] int NULL,
                    [KeyDecisionMaker] nvarchar(max) NULL,
                    [ListedAtStockExchange] bit NULL,
                    [PaidUpCapital] decimal(18,2) NULL,
                    [FaceValueOfShares] decimal(18,2) NULL,
                    [BookValueOfShares] decimal(18,2) NULL,
                    [BusinessProfile] nvarchar(240) NULL,
                    [MonthlyBusinessIncome] decimal(18,2) NULL,
                    [GeographicalCoverage] nvarchar(120) NULL,
                    [NumberOfBranches] int NULL,
                    [GovernmentInstitutionalParticipation] bit NULL,
                    [PromoterStakePercentage] decimal(18,2) NULL,
                    [JVPartnerName] nvarchar(120) NULL,
                    [JVPartnerStake] decimal(18,2) NULL,
                    [CEOOrMDName] nvarchar(50) NULL,
                    [AgeOfCEOOrMD] int NULL,
                    [ExperienceInYears] int NULL,
                    [ResidentialAddress] nvarchar(300) NULL,
                    [WeddingAnniversaryDate] date NULL,
                    [CustomerBusinessTypeCode] nvarchar(50) NULL,
                    [CustomerBusinessSubTypeCode] nvarchar(50) NULL,
                    [IndustrySectorCode] nvarchar(50) NULL,
                    [SubSectorCode] nvarchar(50) NULL,
                    [CRNumber] nvarchar(max) NULL,
                    [CRIssueDate] date NULL,
                    [CRExpiryDate] date NULL,
                    [BusinessActivities] nvarchar(100) NULL,
                    [FactoringApplicable] bit NULL,
                    [FactoringTypeCode] nvarchar(50) NULL,
                    [FactoringLimit] decimal(18,2) NULL,
                    [Covenants] nvarchar(max) NULL,
                    [CovenantClause] nvarchar(max) NULL,
                    [CreatedAtUtc] datetime2 NOT NULL,
                    [UpdatedAtUtc] datetime2 NOT NULL,
                    CONSTRAINT [PK_NonIndividualCustomerDetails] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_NonIndividualCustomerDetails_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE CASCADE
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [demand_billing_stage_runs] (
                    [Id] uniqueidentifier NOT NULL,
                    [DemandRunId] uniqueidentifier NOT NULL,
                    [RevisionNumber] int NOT NULL,
                    [LogicalBillingScopeKey] nvarchar(512) NOT NULL,
                    [Status] nvarchar(40) NOT NULL,
                    [ProcessingCutoffReference] nvarchar(max) NULL,
                    [ScheduleReference] nvarchar(max) NULL,
                    [AllocationPolicyReference] nvarchar(max) NOT NULL,
                    [ChargePolicyReference] nvarchar(max) NOT NULL,
                    [ChargePolicyKind] nvarchar(40) NOT NULL,
                    [JournalBatchReference] nvarchar(max) NULL,
                    [JournalCheckSummary] nvarchar(max) NULL,
                    [BillingSnapshotId] uniqueidentifier NULL,
                    [BillingSnapshotVersion] nvarchar(max) NULL,
                    [EligibleAccountCount] int NOT NULL,
                    [SuccessfulResultCount] int NOT NULL,
                    [FailedResultCount] int NOT NULL,
                    [CreatedAtUtc] datetime2 NOT NULL,
                    [StartedAtUtc] datetime2 NULL,
                    [CompletedAtUtc] datetime2 NULL,
                    [CorrelationId] nvarchar(max) NOT NULL,
                    [Version] rowversion NOT NULL,
                    [DemandRunId1] uniqueidentifier NOT NULL,
                    CONSTRAINT [PK_demand_billing_stage_runs] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_demand_billing_stage_runs_demand_runs_DemandRunId1] FOREIGN KEY ([DemandRunId1]) REFERENCES [demand_runs] ([Id]) ON DELETE CASCADE
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [demand_run_branch_scopes] (
                    [Id] uniqueidentifier NOT NULL,
                    [DemandRunId] uniqueidentifier NOT NULL,
                    [RevisionNumber] int NOT NULL,
                    [BranchId] uniqueidentifier NOT NULL,
                    [SortOrder] int NOT NULL,
                    CONSTRAINT [PK_demand_run_branch_scopes] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_demand_run_branch_scopes_demand_runs_DemandRunId] FOREIGN KEY ([DemandRunId]) REFERENCES [demand_runs] ([Id]) ON DELETE NO ACTION
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [demand_run_revisions] (
                    [Id] uniqueidentifier NOT NULL,
                    [DemandRunId] uniqueidentifier NOT NULL,
                    [RevisionNumber] int NOT NULL,
                    [SupersedesRevisionNumber] int NULL,
                    [Status] nvarchar(40) NOT NULL,
                    [BillingSnapshotId] uniqueidentifier NULL,
                    [DemandSnapshotId] uniqueidentifier NULL,
                    [ProcessingCutoffReference] nvarchar(max) NULL,
                    [RowCount] int NOT NULL,
                    [BatchCount] int NOT NULL,
                    [CurrentDueTotal] decimal(19,2) NOT NULL,
                    [ArrearsTotal] decimal(19,2) NOT NULL,
                    [OdiTotal] decimal(19,2) NOT NULL,
                    [OtherChargesTotal] decimal(19,2) NOT NULL,
                    [TotalCharges] decimal(19,2) NOT NULL,
                    [TotalDemand] decimal(19,2) NOT NULL,
                    [CreatedAtUtc] datetime2 NOT NULL,
                    [CompletedAtUtc] datetime2 NULL,
                    [Version] rowversion NOT NULL,
                    CONSTRAINT [PK_demand_run_revisions] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_demand_run_revisions_demand_runs_DemandRunId] FOREIGN KEY ([DemandRunId]) REFERENCES [demand_runs] ([Id]) ON DELETE NO ACTION
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [demand_snapshots] (
                    [Id] uniqueidentifier NOT NULL,
                    [DemandRunId] uniqueidentifier NOT NULL,
                    [RevisionNumber] int NOT NULL,
                    [BillingSnapshotId] uniqueidentifier NOT NULL,
                    [Version] nvarchar(128) NOT NULL,
                    [RowCount] int NOT NULL,
                    [BatchCount] int NOT NULL,
                    [TotalDemand] decimal(19,2) NOT NULL,
                    [IsPublished] bit NOT NULL,
                    [PublishedAtUtc] datetime2 NULL,
                    [DemandRunId1] uniqueidentifier NOT NULL,
                    CONSTRAINT [PK_demand_snapshots] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_demand_snapshots_demand_runs_DemandRunId1] FOREIGN KEY ([DemandRunId1]) REFERENCES [demand_runs] ([Id]) ON DELETE CASCADE
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [account_kyc_history] (
                    [Id] uniqueidentifier NOT NULL,
                    [AccountId] uniqueidentifier NOT NULL,
                    [Source] nvarchar(20) NOT NULL,
                    [KycStatus] nvarchar(30) NOT NULL,
                    [PanValidation] nvarchar(20) NOT NULL,
                    [PanNameMatch] nvarchar(20) NOT NULL,
                    [AadhaarValidation] nvarchar(20) NOT NULL,
                    [AadhaarAddressMatch] nvarchar(20) NOT NULL,
                    [VerificationSessionId] uniqueidentifier NULL,
                    [ProviderReference] nvarchar(100) NULL,
                    [PreviousStatus] nvarchar(30) NULL,
                    [Reason] nvarchar(500) NULL,
                    [Comment] nvarchar(500) NULL,
                    [ResolutionRequestId] uniqueidentifier NULL,
                    [MakerUserId] uniqueidentifier NULL,
                    [CheckerUserId] uniqueidentifier NULL,
                    [Actor] nvarchar(200) NOT NULL,
                    [CorrelationId] nvarchar(64) NOT NULL,
                    [OccurredAtUtc] datetime2 NOT NULL,
                    CONSTRAINT [PK_account_kyc_history] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_account_kyc_history_loan_accounts_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [loan_accounts] ([Id]) ON DELETE NO ACTION
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [account_kyc_jobs] (
                    [AccountId] uniqueidentifier NOT NULL,
                    [CorrelationId] nvarchar(64) NOT NULL,
                    [Status] nvarchar(20) NOT NULL,
                    [AttemptCount] int NOT NULL,
                    [NextAttemptAtUtc] datetime2 NULL,
                    [ClaimedBy] nvarchar(100) NULL,
                    [LeaseExpiresAtUtc] datetime2 NULL,
                    [FailureReason] nvarchar(100) NULL,
                    [RecheckRequestedBy] nvarchar(200) NULL,
                    [RecheckReason] nvarchar(500) NULL,
                    [CreatedAtUtc] datetime2 NOT NULL,
                    [UpdatedAtUtc] datetime2 NOT NULL,
                    CONSTRAINT [PK_account_kyc_jobs] PRIMARY KEY ([AccountId]),
                    CONSTRAINT [CK_akj_attempts] CHECK ([AttemptCount] >= 0 AND [AttemptCount] <= 10),
                    CONSTRAINT [FK_account_kyc_jobs_loan_accounts_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [loan_accounts] ([Id]) ON DELETE NO ACTION
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [account_kyc_resolution_requests] (
                    [Id] uniqueidentifier NOT NULL,
                    [AccountId] uniqueidentifier NOT NULL,
                    [Status] nvarchar(20) NOT NULL,
                    [MakerUserId] uniqueidentifier NOT NULL,
                    [MakerName] nvarchar(200) NOT NULL,
                    [Reason] nvarchar(500) NOT NULL,
                    [PreviousKycStatus] nvarchar(30) NOT NULL,
                    [SubmittedAtUtc] datetime2 NOT NULL,
                    [CheckerUserId] uniqueidentifier NULL,
                    [CheckerName] nvarchar(200) NULL,
                    [DecisionComment] nvarchar(500) NULL,
                    [DecidedAtUtc] datetime2 NULL,
                    [CorrelationId] nvarchar(64) NOT NULL,
                    [RowVersion] rowversion NOT NULL,
                    CONSTRAINT [PK_account_kyc_resolution_requests] PRIMARY KEY ([Id]),
                    CONSTRAINT [CK_akrr_decision] CHECK ([Status] = 'Pending' OR ([CheckerUserId] IS NOT NULL AND [DecisionComment] IS NOT NULL AND [DecidedAtUtc] IS NOT NULL)),
                    CONSTRAINT [CK_akrr_four_eyes] CHECK ([CheckerUserId] IS NULL OR [CheckerUserId] <> [MakerUserId]),
                    CONSTRAINT [CK_akrr_reason_len] CHECK (LEN(LTRIM(RTRIM([Reason]))) BETWEEN 10 AND 500),
                    CONSTRAINT [FK_account_kyc_resolution_requests_loan_accounts_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [loan_accounts] ([Id]) ON DELETE NO ACTION
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [validation_records] (
                    [Id] uniqueidentifier NOT NULL,
                    [SessionId] uniqueidentifier NULL,
                    [SourceRecordId] uniqueidentifier NULL,
                    [OperationType] int NOT NULL,
                    [ValidationStatus] int NULL,
                    [ComparisonOutcome] int NULL,
                    [Method] int NOT NULL,
                    [CreatedUtc] datetime2 NOT NULL,
                    [ActorReference] nvarchar(200) NOT NULL,
                    [CorrelationId] nvarchar(100) NOT NULL,
                    [SafeReasonCode] nvarchar(100) NULL,
                    [SafeMessage] nvarchar(500) NULL,
                    [MaskedSubjectReference] nvarchar(100) NULL,
                    [ProtectedSearchReference] nvarchar(200) NULL,
                    [DiagnosticReference] nvarchar(100) NULL,
                    [SourceType] int NOT NULL,
                    [SourceSummary_MappingProfile] nvarchar(200) NULL,
                    [SourceSummary_DocumentProvided] bit NOT NULL,
                    [SourceSummary_DocumentContentType] nvarchar(100) NULL,
                    [SourceSummary_DocumentSizeBytes] bigint NULL,
                    [SourceSummary_ProtectedDocumentReferenceId] uniqueidentifier NULL,
                    [SourceSummary_ExtractedValueKeysJson] nvarchar(2000) NOT NULL,
                    [SourceSummary_ExtractionCompleted] bit NOT NULL,
                    [ProtectedDocumentReferenceId] uniqueidentifier NULL,
                    CONSTRAINT [PK_validation_records] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_validation_records_protected_document_references_ProtectedDocumentReferenceId] FOREIGN KEY ([ProtectedDocumentReferenceId]) REFERENCES [protected_document_references] ([Id]) ON DELETE NO ACTION,
                    CONSTRAINT [FK_validation_records_verification_sessions_SessionId] FOREIGN KEY ([SessionId]) REFERENCES [verification_sessions] ([Id]) ON DELETE NO ACTION
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [demand_billing_period_results] (
                    [Id] uniqueidentifier NOT NULL,
                    [BillingStageRunId] uniqueidentifier NOT NULL,
                    [AccountId] uniqueidentifier NOT NULL,
                    [AccountDisplay] nvarchar(max) NOT NULL,
                    [CustomerDisplay] nvarchar(max) NOT NULL,
                    [CustomerId] uniqueidentifier NOT NULL,
                    [LineOfBusinessId] uniqueidentifier NOT NULL,
                    [BranchId] uniqueidentifier NOT NULL,
                    [AccountStatusAtCutoff] nvarchar(max) NOT NULL,
                    [IsEligible] bit NOT NULL,
                    [Status] nvarchar(30) NOT NULL,
                    [ScheduleId] uniqueidentifier NULL,
                    [ScheduleEntryId] uniqueidentifier NULL,
                    [ScheduleReference] nvarchar(max) NULL,
                    [ScheduledPrincipal] decimal(19,2) NOT NULL,
                    [ScheduledInterestOrEmi] decimal(19,2) NOT NULL,
                    [ScheduledInstallment] decimal(19,2) NOT NULL,
                    [CurrentDue] decimal(19,2) NOT NULL,
                    [Arrears] decimal(19,2) NOT NULL,
                    [Odi] decimal(19,2) NOT NULL,
                    [OtherCharges] decimal(19,2) NOT NULL,
                    [AllocationPolicyReference] nvarchar(max) NOT NULL,
                    [ChargePolicyReference] nvarchar(max) NOT NULL,
                    [JournalReference] nvarchar(max) NULL,
                    [JournalCheckSummary] nvarchar(max) NULL,
                    [ProcessingCutoffReference] nvarchar(max) NULL,
                    [CreatedAtUtc] datetime2 NOT NULL,
                    CONSTRAINT [PK_demand_billing_period_results] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_demand_billing_period_results_demand_billing_stage_runs_BillingStageRunId] FOREIGN KEY ([BillingStageRunId]) REFERENCES [demand_billing_stage_runs] ([Id]) ON DELETE NO ACTION
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [demand_billing_snapshots] (
                    [Id] uniqueidentifier NOT NULL,
                    [BillingStageRunId] uniqueidentifier NOT NULL,
                    [RevisionNumber] int NOT NULL,
                    [Version] nvarchar(128) NOT NULL,
                    [LogicalScopeKey] nvarchar(512) NOT NULL,
                    [ProcessingCutoffReference] nvarchar(max) NULL,
                    [ResultCount] int NOT NULL,
                    [CurrentDueTotal] decimal(19,2) NOT NULL,
                    [ArrearsTotal] decimal(19,2) NOT NULL,
                    [OdiTotal] decimal(19,2) NOT NULL,
                    [OtherChargesTotal] decimal(19,2) NOT NULL,
                    [JournalBatchReference] nvarchar(max) NULL,
                    [JournalCheckSummary] nvarchar(max) NULL,
                    [IsPublished] bit NOT NULL,
                    [ContentFingerprint] nvarchar(128) NOT NULL,
                    [ActorId] nvarchar(max) NOT NULL,
                    [Source] nvarchar(max) NOT NULL,
                    [CorrelationId] nvarchar(max) NOT NULL,
                    [PublishedAtUtc] datetime2 NULL,
                    [BillingStageRunId1] uniqueidentifier NOT NULL,
                    CONSTRAINT [PK_demand_billing_snapshots] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_demand_billing_snapshots_demand_billing_stage_runs_BillingStageRunId1] FOREIGN KEY ([BillingStageRunId1]) REFERENCES [demand_billing_stage_runs] ([Id]) ON DELETE CASCADE
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [demand_batches] (
                    [Id] uniqueidentifier NOT NULL,
                    [DemandRunRevisionId] uniqueidentifier NOT NULL,
                    [DemandSnapshotId] uniqueidentifier NOT NULL,
                    [DemandRunId] uniqueidentifier NOT NULL,
                    [RevisionNumber] int NOT NULL,
                    [BranchId] uniqueidentifier NOT NULL,
                    [LineOfBusinessId] uniqueidentifier NOT NULL,
                    [Frequency] nvarchar(40) NOT NULL,
                    [PeriodYear] int NOT NULL,
                    [PeriodMonth] int NOT NULL,
                    [Status] nvarchar(30) NOT NULL,
                    [RowCount] int NOT NULL,
                    [CurrentDueTotal] decimal(19,2) NOT NULL,
                    [ArrearsTotal] decimal(19,2) NOT NULL,
                    [OdiTotal] decimal(19,2) NOT NULL,
                    [OtherChargesTotal] decimal(19,2) NOT NULL,
                    [TotalCharges] decimal(19,2) NOT NULL,
                    [TotalDemand] decimal(19,2) NOT NULL,
                    [SpoolIdempotencyKey] nvarchar(300) NOT NULL,
                    [LastSpoolActorId] nvarchar(max) NULL,
                    [LastSpoolSource] int NULL,
                    [LastSpooledAtUtc] datetime2 NULL,
                    [FailureClass] int NULL,
                    [FailureCode] nvarchar(max) NULL,
                    [FailureReason] nvarchar(max) NULL,
                    [Version] rowversion NOT NULL,
                    CONSTRAINT [PK_demand_batches] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_demand_batches_demand_run_revisions_DemandRunRevisionId] FOREIGN KEY ([DemandRunRevisionId]) REFERENCES [demand_run_revisions] ([Id]) ON DELETE CASCADE
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [demand_billing_allocation_evidence] (
                    [Id] uniqueidentifier NOT NULL,
                    [BillingStageRunId] uniqueidentifier NOT NULL,
                    [BillingPeriodResultId] uniqueidentifier NOT NULL,
                    [EventType] nvarchar(30) NOT NULL,
                    [SourceEventId] uniqueidentifier NOT NULL,
                    [SourceEventVersion] nvarchar(max) NULL,
                    [EventEffectiveUtc] datetime2 NULL,
                    [AllocationPolicyReference] nvarchar(max) NOT NULL,
                    [AllocationSequence] int NOT NULL,
                    [AllocatedAmount] decimal(19,2) NOT NULL,
                    [TargetComponent] nvarchar(max) NOT NULL,
                    [Outcome] nvarchar(30) NOT NULL,
                    [SafeReason] nvarchar(max) NOT NULL,
                    [ApplicationKey] nvarchar(300) NOT NULL,
                    CONSTRAINT [PK_demand_billing_allocation_evidence] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_demand_billing_allocation_evidence_demand_billing_period_results_BillingPeriodResultId] FOREIGN KEY ([BillingPeriodResultId]) REFERENCES [demand_billing_period_results] ([Id]) ON DELETE NO ACTION,
                    CONSTRAINT [FK_demand_billing_allocation_evidence_demand_billing_stage_runs_BillingStageRunId] FOREIGN KEY ([BillingStageRunId]) REFERENCES [demand_billing_stage_runs] ([Id]) ON DELETE CASCADE
                );
                """);

            migrationBuilder.Sql("""
                CREATE TABLE [demand_rows] (
                    [Id] uniqueidentifier NOT NULL,
                    [DemandRunRevisionId] uniqueidentifier NOT NULL,
                    [DemandSnapshotId] uniqueidentifier NOT NULL,
                    [DemandBatchId] uniqueidentifier NOT NULL,
                    [BillingPeriodResultId] uniqueidentifier NOT NULL,
                    [AccountId] uniqueidentifier NOT NULL,
                    [CustomerId] uniqueidentifier NOT NULL,
                    [LineOfBusinessId] uniqueidentifier NOT NULL,
                    [BranchId] uniqueidentifier NOT NULL,
                    [AccountDisplay] nvarchar(200) NOT NULL,
                    [CustomerDisplay] nvarchar(200) NOT NULL,
                    [Status] nvarchar(30) NOT NULL,
                    [CurrentDue] decimal(19,2) NOT NULL,
                    [Arrears] decimal(19,2) NOT NULL,
                    [Odi] decimal(19,2) NOT NULL,
                    [OtherCharges] decimal(19,2) NOT NULL,
                    [TotalCharges] decimal(19,2) NOT NULL,
                    [TotalDemand] decimal(19,2) NOT NULL,
                    [IsZeroDemand] bit NOT NULL,
                    [ScheduleReference] nvarchar(max) NULL,
                    [ProcessingCutoffReference] nvarchar(max) NULL,
                    [OrderingKey] nvarchar(200) NOT NULL,
                    CONSTRAINT [PK_demand_rows] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_demand_rows_demand_batches_DemandBatchId] FOREIGN KEY ([DemandBatchId]) REFERENCES [demand_batches] ([Id]) ON DELETE NO ACTION,
                    CONSTRAINT [FK_demand_rows_demand_run_revisions_DemandRunRevisionId] FOREIGN KEY ([DemandRunRevisionId]) REFERENCES [demand_run_revisions] ([Id]) ON DELETE NO ACTION
                );
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_account_audit_entries_AccountId_OccurredAtUtc] ON [account_audit_entries] ([AccountId], [OccurredAtUtc]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_account_creation_requests_ApplicationId] ON [account_creation_requests] ([ApplicationId]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_account_creation_requests_Status_LeaseExpiresAtUtc] ON [account_creation_requests] ([Status], [LeaseExpiresAtUtc]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_account_creation_requests_Status_NextAttemptAtUtc] ON [account_creation_requests] ([Status], [NextAttemptAtUtc]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_account_kyc_history_AccountId_OccurredAtUtc] ON [account_kyc_history] ([AccountId], [OccurredAtUtc]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_account_kyc_jobs_Status_LeaseExpiresAtUtc] ON [account_kyc_jobs] ([Status], [LeaseExpiresAtUtc]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_account_kyc_jobs_Status_NextAttemptAtUtc] ON [account_kyc_jobs] ([Status], [NextAttemptAtUtc]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_account_kyc_resolution_requests_AccountId_SubmittedAtUtc] ON [account_kyc_resolution_requests] ([AccountId], [SubmittedAtUtc]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_account_kyc_resolution_requests_Status_SubmittedAtUtc] ON [account_kyc_resolution_requests] ([Status], [SubmittedAtUtc]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [UX_account_kyc_resolution_pending] ON [account_kyc_resolution_requests] ([AccountId]) WHERE [Status] = 'Pending';
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_application_installments_ScheduleId_InstallmentNumber] ON [application_installments] ([ScheduleId], [InstallmentNumber]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_application_schedules_ApplicationId] ON [application_schedules] ([ApplicationId]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_application_status_audit_entries_ApplicationId_ChangedAtUtc] ON [application_status_audit_entries] ([ApplicationId], [ChangedAtUtc]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_applications_ApplicationNumber] ON [applications] ([ApplicationNumber]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_applications_BranchId] ON [applications] ([BranchId]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_applications_CreatedAtUtc_ApplicationNumber] ON [applications] ([CreatedAtUtc], [ApplicationNumber]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_applications_CustomerId] ON [applications] ([CustomerId]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_applications_LineOfBusinessId] ON [applications] ([LineOfBusinessId]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_applications_ProductCode] ON [applications] ([ProductCode]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_applications_SchemeCode] ON [applications] ([SchemeCode]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_CustomerAddresses_CustomerId] ON [CustomerAddresses] ([CustomerId]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_CustomerAddresses_CustomerId_AddressType] ON [CustomerAddresses] ([CustomerId], [AddressType]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_CustomerAuditEntries_ActorId] ON [CustomerAuditEntries] ([ActorId]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_CustomerAuditEntries_CustomerId_CreatedAtUtc] ON [CustomerAuditEntries] ([CustomerId], [CreatedAtUtc]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_CustomerBankAccounts_CustomerId] ON [CustomerBankAccounts] ([CustomerId]) WHERE [IsDefault] = 1;
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_CustomerBankAccounts_CustomerId_NormalizedDuplicateKey] ON [CustomerBankAccounts] ([CustomerId], [NormalizedDuplicateKey]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_CustomerDocumentReferences_CustomerId] ON [CustomerDocumentReferences] ([CustomerId]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_CustomerDocumentReferences_CustomerId_DocumentDefinitionId] ON [CustomerDocumentReferences] ([CustomerId], [DocumentDefinitionId]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_CustomerFactoringSubLimits_CustomerId] ON [CustomerFactoringSubLimits] ([CustomerId]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_CustomerTrackEntries_CustomerId] ON [CustomerTrackEntries] ([CustomerId]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_CustomerTrackEntries_CustomerId_AccountNumber_TrackTypeCode] ON [CustomerTrackEntries] ([CustomerId], [AccountNumber], [TrackTypeCode]) WHERE [AccountNumber] IS NOT NULL;
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_demand_audit_entries_DemandRunId_OccurredAtUtc] ON [demand_audit_entries] ([DemandRunId], [OccurredAtUtc]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_demand_batches_DemandRunRevisionId] ON [demand_batches] ([DemandRunRevisionId]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_demand_batches_DemandSnapshotId_BranchId] ON [demand_batches] ([DemandSnapshotId], [BranchId]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_demand_batches_PeriodYear_PeriodMonth_BranchId_Status] ON [demand_batches] ([PeriodYear], [PeriodMonth], [BranchId], [Status]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_demand_billing_allocation_evidence_ApplicationKey] ON [demand_billing_allocation_evidence] ([ApplicationKey]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_demand_billing_allocation_evidence_BillingPeriodResultId] ON [demand_billing_allocation_evidence] ([BillingPeriodResultId]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_demand_billing_allocation_evidence_BillingStageRunId] ON [demand_billing_allocation_evidence] ([BillingStageRunId]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_demand_billing_period_results_BillingStageRunId_AccountId] ON [demand_billing_period_results] ([BillingStageRunId], [AccountId]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_demand_billing_snapshots_BillingStageRunId_RevisionNumber_IsPublished] ON [demand_billing_snapshots] ([BillingStageRunId], [RevisionNumber], [IsPublished]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_demand_billing_snapshots_BillingStageRunId1] ON [demand_billing_snapshots] ([BillingStageRunId1]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_demand_billing_stage_runs_DemandRunId1] ON [demand_billing_stage_runs] ([DemandRunId1]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_demand_billing_stage_runs_LogicalBillingScopeKey_RevisionNumber] ON [demand_billing_stage_runs] ([LogicalBillingScopeKey], [RevisionNumber]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_demand_failures_DemandRunId_CreatedAtUtc] ON [demand_failures] ([DemandRunId], [CreatedAtUtc]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_demand_processing_leases_LogicalScopeKey] ON [demand_processing_leases] ([LogicalScopeKey]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_demand_rows_BranchId_LineOfBusinessId_OrderingKey] ON [demand_rows] ([BranchId], [LineOfBusinessId], [OrderingKey]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_demand_rows_DemandBatchId] ON [demand_rows] ([DemandBatchId]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_demand_rows_DemandRunRevisionId] ON [demand_rows] ([DemandRunRevisionId]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_demand_rows_DemandSnapshotId_AccountId] ON [demand_rows] ([DemandSnapshotId], [AccountId]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_demand_run_branch_scopes_DemandRunId_RevisionNumber_BranchId] ON [demand_run_branch_scopes] ([DemandRunId], [RevisionNumber], [BranchId]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_demand_run_revisions_DemandRunId_RevisionNumber] ON [demand_run_revisions] ([DemandRunId], [RevisionNumber]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_demand_runs_LogicalScopeKey_CurrentRevisionNumber] ON [demand_runs] ([LogicalScopeKey], [CurrentRevisionNumber]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_demand_runs_PeriodYear_PeriodMonth_LineOfBusinessId_Status] ON [demand_runs] ([PeriodYear], [PeriodMonth], [LineOfBusinessId], [Status]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_demand_snapshots_DemandRunId_RevisionNumber_IsPublished] ON [demand_snapshots] ([DemandRunId], [RevisionNumber], [IsPublished]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_demand_snapshots_DemandRunId1] ON [demand_snapshots] ([DemandRunId1]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_IndividualCustomerDetails_CustomerId] ON [IndividualCustomerDetails] ([CustomerId]);
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX [IX_NonIndividualCustomerDetails_CustomerId] ON [NonIndividualCustomerDetails] ([CustomerId]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_protected_document_references_ContentHash] ON [protected_document_references] ([ContentHash]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_validation_records_CreatedUtc_Id] ON [validation_records] ([CreatedUtc], [Id]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_validation_records_OperationType_ValidationStatus_ComparisonOutcome_Method] ON [validation_records] ([OperationType], [ValidationStatus], [ComparisonOutcome], [Method]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_validation_records_ProtectedDocumentReferenceId] ON [validation_records] ([ProtectedDocumentReferenceId]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_validation_records_ProtectedSearchReference] ON [validation_records] ([ProtectedSearchReference]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_validation_records_SessionId_CreatedUtc] ON [validation_records] ([SessionId], [CreatedUtc]);
                """);

            migrationBuilder.Sql("""
                CREATE INDEX [IX_verification_sessions_CorrelationId] ON [verification_sessions] ([CorrelationId]);
                """);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "demand_rows");
            migrationBuilder.DropTable(name: "demand_billing_allocation_evidence");
            migrationBuilder.DropTable(name: "demand_batches");
            migrationBuilder.DropTable(name: "demand_billing_snapshots");
            migrationBuilder.DropTable(name: "demand_billing_period_results");
            migrationBuilder.DropTable(name: "validation_records");
            migrationBuilder.DropTable(name: "account_kyc_resolution_requests");
            migrationBuilder.DropTable(name: "account_kyc_jobs");
            migrationBuilder.DropTable(name: "account_kyc_history");
            migrationBuilder.DropTable(name: "demand_snapshots");
            migrationBuilder.DropTable(name: "demand_run_revisions");
            migrationBuilder.DropTable(name: "demand_run_branch_scopes");
            migrationBuilder.DropTable(name: "demand_billing_stage_runs");
            migrationBuilder.DropTable(name: "NonIndividualCustomerDetails");
            migrationBuilder.DropTable(name: "IndividualCustomerDetails");
            migrationBuilder.DropTable(name: "CustomerTrackEntries");
            migrationBuilder.DropTable(name: "CustomerFactoringSubLimits");
            migrationBuilder.DropTable(name: "CustomerDocumentReferences");
            migrationBuilder.DropTable(name: "CustomerBankAccounts");
            migrationBuilder.DropTable(name: "CustomerAddresses");
            migrationBuilder.DropTable(name: "application_installments");
            migrationBuilder.DropTable(name: "verification_sessions");
            migrationBuilder.DropTable(name: "service_credentials");
            migrationBuilder.DropTable(name: "protected_document_references");
            migrationBuilder.DropTable(name: "JvPostingInboxes");
            migrationBuilder.DropTable(name: "demand_runs");
            migrationBuilder.DropTable(name: "demand_processing_leases");
            migrationBuilder.DropTable(name: "demand_failures");
            migrationBuilder.DropTable(name: "demand_audit_entries");
            migrationBuilder.DropTable(name: "CustomerAuditEntries");
            migrationBuilder.DropTable(name: "applications");
            migrationBuilder.DropTable(name: "application_status_audit_entries");
            migrationBuilder.DropTable(name: "application_schedules");
            migrationBuilder.DropTable(name: "account_creation_requests");
            migrationBuilder.DropTable(name: "account_audit_entries");
        }
    }
}
