using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Finnova.Repository.Migrations
{
    /// <inheritdoc />
    public partial class AddDebtCollectionFeatures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "aging_bucket_configs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    IsCurrent = table.Column<bool>(type: "bit", nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_aging_bucket_configs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "debt_collector_allocation_rules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    DebtCollectorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DaySlabCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Severity = table.Column<int>(type: "int", nullable: true),
                    LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RegionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    MaxActiveAccounts = table.Column<int>(type: "int", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_debt_collector_allocation_rules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "debt_collector_assignment_history",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousDebtCollectorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NewDebtCollectorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Action = table.Column<int>(type: "int", nullable: false),
                    Source = table.Column<int>(type: "int", nullable: false),
                    ReasonCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActorId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DaySlabCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    OverdueDays = table.Column<int>(type: "int", nullable: true),
                    TransferId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EffectiveDate = table.Column<DateOnly>(type: "date", nullable: true),
                    OverdueAmount = table.Column<decimal>(type: "decimal(19,2)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_debt_collector_assignment_history", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "debt_collector_assignment_runs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Trigger = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PeriodYear = table.Column<int>(type: "int", nullable: false),
                    PeriodMonth = table.Column<int>(type: "int", nullable: false),
                    AsOfDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DemandSourceKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    BucketConfigVersion = table.Column<int>(type: "int", nullable: false),
                    Evaluated = table.Column<int>(type: "int", nullable: false),
                    Assigned = table.Column<int>(type: "int", nullable: false),
                    Reassigned = table.Column<int>(type: "int", nullable: false),
                    Unchanged = table.Column<int>(type: "int", nullable: false),
                    Released = table.Column<int>(type: "int", nullable: false),
                    Unassigned = table.Column<int>(type: "int", nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FailureReason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_debt_collector_assignment_runs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "debt_collector_assignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DebtCollectorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DaySlabCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Severity = table.Column<int>(type: "int", nullable: false),
                    OverdueDays = table.Column<int>(type: "int", nullable: false),
                    OverdueAmount = table.Column<decimal>(type: "decimal(19,2)", nullable: false),
                    DemandPeriodYear = table.Column<int>(type: "int", nullable: false),
                    DemandPeriodMonth = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Source = table.Column<int>(type: "int", nullable: false),
                    RuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssignmentRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BucketConfigVersion = table.Column<int>(type: "int", nullable: false),
                    AssignedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReleasedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AssignedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CategoryOverride = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_debt_collector_assignments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "debt_collector_due_transfers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FromDebtCollectorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ToDebtCollectorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ToCategory = table.Column<int>(type: "int", nullable: true),
                    DemandPeriodYear = table.Column<int>(type: "int", nullable: false),
                    DemandPeriodMonth = table.Column<int>(type: "int", nullable: false),
                    EffectiveDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    AccountCount = table.Column<int>(type: "int", nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(19,2)", nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_debt_collector_due_transfers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "debt_collector_master_audit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CollectorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<int>(type: "int", nullable: false),
                    OldValues = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    NewValues = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Summary = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ChangedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ChangedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_debt_collector_master_audit", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "debt_collector_masters",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CollectorType = table.Column<int>(type: "int", nullable: false),
                    UserAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Address = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NextLevelUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SuperLevelUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_debt_collector_masters", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "debt_collector_rule_audit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<int>(type: "int", nullable: false),
                    OldValues = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    NewValues = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Summary = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ChangedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ChangedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_debt_collector_rule_audit", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "aging_day_slabs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConfigId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FromDay = table.Column<int>(type: "int", nullable: false),
                    ToDay = table.Column<int>(type: "int", nullable: false),
                    Category = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_aging_day_slabs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_aging_day_slabs_aging_bucket_configs_ConfigId",
                        column: x => x.ConfigId,
                        principalTable: "aging_bucket_configs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "aging_value_slabs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConfigId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Severity = table.Column<int>(type: "int", nullable: false),
                    FromValue = table.Column<long>(type: "bigint", nullable: false),
                    ToValue = table.Column<long>(type: "bigint", nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_aging_value_slabs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_aging_value_slabs_aging_bucket_configs_ConfigId",
                        column: x => x.ConfigId,
                        principalTable: "aging_bucket_configs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "debt_collector_targets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CollectorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Period = table.Column<int>(type: "int", nullable: false),
                    LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TargetAmount = table.Column<decimal>(type: "decimal(19,2)", nullable: false),
                    CommissionPercent = table.Column<decimal>(type: "decimal(5,2)", nullable: false),
                    SpecialCommissionPercent = table.Column<decimal>(type: "decimal(5,2)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_debt_collector_targets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_debt_collector_targets_debt_collector_masters_CollectorId",
                        column: x => x.CollectorId,
                        principalTable: "debt_collector_masters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "programs",
                columns: new[] { "Id", "CreatedAt", "DisplayName", "IsActive", "Module", "ProgramName", "UpdatedAt" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0001-000000000026"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Aging Bucket Master", true, "Collections", "AgingBucketMaster", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000027"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Debt Collector Allocation Rules", true, "Collections", "DebtCollectorAllocationRule", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000028"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Debt Collector Assignments", true, "Collections", "DebtCollectorAssignment", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000029"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Debt Collector Master", true, "Collections", "DebtCollectorMaster", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000030"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Debt Collector Dues Reassignment", true, "Collections", "DebtCollectorTransfer", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.CreateIndex(
                name: "IX_aging_bucket_configs_current_scope",
                table: "aging_bucket_configs",
                columns: new[] { "LineOfBusinessId", "BranchId" },
                unique: true,
                filter: "[IsCurrent] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_aging_bucket_configs_LineOfBusinessId_BranchId_VersionNumber",
                table: "aging_bucket_configs",
                columns: new[] { "LineOfBusinessId", "BranchId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_aging_day_slabs_ConfigId_Code",
                table: "aging_day_slabs",
                columns: new[] { "ConfigId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_aging_value_slabs_ConfigId_Severity",
                table: "aging_value_slabs",
                columns: new[] { "ConfigId", "Severity" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_allocation_rules_Code",
                table: "debt_collector_allocation_rules",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_allocation_rules_DaySlabCode_IsActive",
                table: "debt_collector_allocation_rules",
                columns: new[] { "DaySlabCode", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_allocation_rules_DebtCollectorId_DaySlabCode_Severity_LineOfBusinessId_BranchId_RegionId",
                table: "debt_collector_allocation_rules",
                columns: new[] { "DebtCollectorId", "DaySlabCode", "Severity", "LineOfBusinessId", "BranchId", "RegionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_assignment_history_AccountId_OccurredAtUtc",
                table: "debt_collector_assignment_history",
                columns: new[] { "AccountId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_assignment_history_RunId_Action",
                table: "debt_collector_assignment_history",
                columns: new[] { "RunId", "Action" });

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_assignment_history_TransferId",
                table: "debt_collector_assignment_history",
                column: "TransferId");

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_assignment_runs_IdempotencyKey",
                table: "debt_collector_assignment_runs",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_assignment_runs_LineOfBusinessId_StartedAtUtc",
                table: "debt_collector_assignment_runs",
                columns: new[] { "LineOfBusinessId", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_assignments_AccountId",
                table: "debt_collector_assignments",
                column: "AccountId",
                unique: true,
                filter: "[Status] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_assignments_DebtCollectorId_Status",
                table: "debt_collector_assignments",
                columns: new[] { "DebtCollectorId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_assignments_LineOfBusinessId_BranchId_Status",
                table: "debt_collector_assignments",
                columns: new[] { "LineOfBusinessId", "BranchId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_due_transfers_FromDebtCollectorId",
                table: "debt_collector_due_transfers",
                column: "FromDebtCollectorId");

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_due_transfers_IdempotencyKey",
                table: "debt_collector_due_transfers",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_due_transfers_LineOfBusinessId_CreatedAtUtc",
                table: "debt_collector_due_transfers",
                columns: new[] { "LineOfBusinessId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_due_transfers_ToDebtCollectorId",
                table: "debt_collector_due_transfers",
                column: "ToDebtCollectorId");

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_master_audit_CollectorId_ChangedAtUtc",
                table: "debt_collector_master_audit",
                columns: new[] { "CollectorId", "ChangedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_masters_Code",
                table: "debt_collector_masters",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_masters_EntityId",
                table: "debt_collector_masters",
                column: "EntityId");

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_masters_LineOfBusinessId_BranchId_IsActive",
                table: "debt_collector_masters",
                columns: new[] { "LineOfBusinessId", "BranchId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_masters_UserAccountId",
                table: "debt_collector_masters",
                column: "UserAccountId",
                unique: true,
                filter: "[UserAccountId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_rule_audit_RuleId_ChangedAtUtc",
                table: "debt_collector_rule_audit",
                columns: new[] { "RuleId", "ChangedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_targets_CollectorId_LineOfBusinessId_Period",
                table: "debt_collector_targets",
                columns: new[] { "CollectorId", "LineOfBusinessId", "Period" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "aging_day_slabs");

            migrationBuilder.DropTable(
                name: "aging_value_slabs");

            migrationBuilder.DropTable(
                name: "debt_collector_allocation_rules");

            migrationBuilder.DropTable(
                name: "debt_collector_assignment_history");

            migrationBuilder.DropTable(
                name: "debt_collector_assignment_runs");

            migrationBuilder.DropTable(
                name: "debt_collector_assignments");

            migrationBuilder.DropTable(
                name: "debt_collector_due_transfers");

            migrationBuilder.DropTable(
                name: "debt_collector_master_audit");

            migrationBuilder.DropTable(
                name: "debt_collector_rule_audit");

            migrationBuilder.DropTable(
                name: "debt_collector_targets");

            migrationBuilder.DropTable(
                name: "aging_bucket_configs");

            migrationBuilder.DropTable(
                name: "debt_collector_masters");

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000026"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000027"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000028"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000029"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000030"));
        }
    }
}
