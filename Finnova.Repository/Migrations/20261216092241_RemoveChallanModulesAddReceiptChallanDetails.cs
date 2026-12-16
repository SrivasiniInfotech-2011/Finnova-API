using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Finnova.Repository.Migrations
{
    /// <inheritdoc />
    public partial class RemoveChallanModulesAddReceiptChallanDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Remove user-granted access to the retired Challan screens first; the program rows are referenced with ON DELETE RESTRICT.
            migrationBuilder.Sql("DELETE FROM [user_access_assignments] WHERE [ProgramId] IN ('00000000-0000-0000-0001-000000000016', '00000000-0000-0000-0001-000000000018');");
            migrationBuilder.Sql("DELETE FROM [functional_group_functions] WHERE [ProgramId] IN ('00000000-0000-0000-0001-000000000016', '00000000-0000-0000-0001-000000000018');");

            migrationBuilder.DropTable(
                name: "challan_audit_entries");

            migrationBuilder.DropTable(
                name: "challan_generation_idempotencies");

            migrationBuilder.DropTable(
                name: "challan_routing_snapshots");

            migrationBuilder.DropTable(
                name: "challan_rule_set_audit_entries");

            migrationBuilder.DropTable(
                name: "challan_rule_set_drawee_bank_rows");

            migrationBuilder.DropTable(
                name: "challan_rule_set_idempotencies");

            migrationBuilder.DropTable(
                name: "challan_rules");

            migrationBuilder.DropTable(
                name: "challan_receipts");

            migrationBuilder.DropTable(
                name: "challan_rule_sets");

            migrationBuilder.DropTable(
                name: "challans");

            migrationBuilder.DeleteData(
                table: "role_center_programs",
                keyColumns: new[] { "ProgramId", "RoleCenterId" },
                keyValues: new object[] { new Guid("00000000-0000-0000-0001-000000000016"), new Guid("00000000-0000-0000-0003-000000000001") });

            migrationBuilder.DeleteData(
                table: "role_center_programs",
                keyColumns: new[] { "ProgramId", "RoleCenterId" },
                keyValues: new object[] { new Guid("00000000-0000-0000-0001-000000000018"), new Guid("00000000-0000-0000-0003-000000000002") });

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000016"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000018"));

            migrationBuilder.DropColumn(
                name: "ChallanId",
                table: "receipts");

            migrationBuilder.DropColumn(
                name: "IsChallaned",
                table: "receipts");

            migrationBuilder.CreateTable(
                name: "receipt_challan_details",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChallanNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ChallanDate = table.Column<DateOnly>(type: "date", nullable: false),
                    FaBankAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BankName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    BankBranch = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    AccountNo = table.Column<string>(type: "nvarchar(34)", maxLength: 34, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DepositorName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Remarks = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_receipt_challan_details", x => x.Id);
                    table.ForeignKey(
                        name: "FK_receipt_challan_details_receipts_ReceiptId",
                        column: x => x.ReceiptId,
                        principalTable: "receipts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_receipt_challan_details_ReceiptId",
                table: "receipt_challan_details",
                column: "ReceiptId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "receipt_challan_details");

            migrationBuilder.AddColumn<Guid>(
                name: "ChallanId",
                table: "receipts",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsChallaned",
                table: "receipts",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "challan_audit_entries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ChallanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CorrelationId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SafeDetailsJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_challan_audit_entries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "challan_generation_idempotencies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChallanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Fingerprint = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Key = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Operation = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_challan_generation_idempotencies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "challan_rule_set_audit_entries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AfterSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    BeforeSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ChallanRuleSetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChangedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ChangedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    MappingRowId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Operation = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    RuleVersion = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_challan_rule_set_audit_entries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "challan_rule_set_idempotencies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Operation = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    RequestFingerprint = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ResultJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_challan_rule_set_idempotencies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "challan_rule_sets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountNumberSnapshot = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DepositBankAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepositBankBranchSnapshot = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    DepositBankCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DepositBankNameSnapshot = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    GlCodeSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Lifecycle = table.Column<int>(type: "int", nullable: false),
                    LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MicrCodeSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    RunningRuleVersion = table.Column<long>(type: "bigint", nullable: false),
                    SlCodeSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_challan_rule_sets", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "challan_rules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DraweeBankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FormatPattern = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    RoutingTarget = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RuleCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ValidationExpression = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_challan_rules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "challans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChallanDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ChallanNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DepositBankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepositBankNameSnapshot = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    JournalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    JveRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    JveSubmissionClaimExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    JveSubmissionClaimId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PostingFailureCode = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PostingFailureMessage = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PostingStatus = table.Column<int>(type: "int", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    SelectedReceiptCount = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    TotalAmountInr = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_challans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "challan_rule_set_drawee_bank_rows",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChallanRuleSetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DraweeBankKey = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsOthers = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_challan_rule_set_drawee_bank_rows", x => x.Id);
                    table.ForeignKey(
                        name: "FK_challan_rule_set_drawee_bank_rows_challan_rule_sets_ChallanRuleSetId",
                        column: x => x.ChallanRuleSetId,
                        principalTable: "challan_rule_sets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "challan_receipts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AmountInr = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ChallanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DraweeBankSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    EntityCustomerCodeSnapshot = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntityCustomerNameSnapshot = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    InstrumentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    LocationSnapshot = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptNumberSnapshot = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_challan_receipts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_challan_receipts_challans_ChallanId",
                        column: x => x.ChallanId,
                        principalTable: "challans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "challan_routing_snapshots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountNumberSnapshot = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ChallanReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DepositBankAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepositBankBranch = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DepositBankCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    DepositBankName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DraweeBankClearingGlReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    GlCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    MatchedDraweeBankKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    MicrCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ResolvedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RuleSetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleVersion = table.Column<long>(type: "bigint", nullable: false),
                    SlCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    UsedOthers = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_challan_routing_snapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_challan_routing_snapshots_challan_receipts_ChallanReceiptId",
                        column: x => x.ChallanReceiptId,
                        principalTable: "challan_receipts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "programs",
                columns: new[] { "Id", "CreatedAt", "DisplayName", "IsActive", "Module", "ProgramName", "UpdatedAt" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0001-000000000016"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Challan Rule Creation", true, "SystemAdmin", "ChallanRuleCreation", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000018"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Challan Generation", true, "Origination", "ChallanGeneration", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.InsertData(
                table: "role_center_programs",
                columns: new[] { "ProgramId", "RoleCenterId" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0001-000000000016"), new Guid("00000000-0000-0000-0003-000000000001") },
                    { new Guid("00000000-0000-0000-0001-000000000018"), new Guid("00000000-0000-0000-0003-000000000002") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_challan_audit_entries_ChallanId_OccurredAtUtc_Id",
                table: "challan_audit_entries",
                columns: new[] { "ChallanId", "OccurredAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_challan_generation_idempotencies_Operation_Key",
                table: "challan_generation_idempotencies",
                columns: new[] { "Operation", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_challan_receipts_ChallanId",
                table: "challan_receipts",
                column: "ChallanId");

            migrationBuilder.CreateIndex(
                name: "IX_challan_receipts_ReceiptId",
                table: "challan_receipts",
                column: "ReceiptId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_challan_routing_snapshots_ChallanReceiptId",
                table: "challan_routing_snapshots",
                column: "ChallanReceiptId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_challan_rule_set_audit_entries_ChallanRuleSetId_ChangedAtUtc_Id",
                table: "challan_rule_set_audit_entries",
                columns: new[] { "ChallanRuleSetId", "ChangedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_challan_rule_set_drawee_bank_rows_ChallanRuleSetId_DraweeBankKey_IsActive",
                table: "challan_rule_set_drawee_bank_rows",
                columns: new[] { "ChallanRuleSetId", "DraweeBankKey", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_challan_rule_set_idempotencies_Operation_Key",
                table: "challan_rule_set_idempotencies",
                columns: new[] { "Operation", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_challan_rule_sets_LineOfBusinessId_BranchId_DepositBankCode",
                table: "challan_rule_sets",
                columns: new[] { "LineOfBusinessId", "BranchId", "DepositBankCode" },
                unique: true,
                filter: "[Lifecycle] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_challan_rules_DraweeBankId_RuleCode",
                table: "challan_rules",
                columns: new[] { "DraweeBankId", "RuleCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_challans_ChallanNumber",
                table: "challans",
                column: "ChallanNumber",
                unique: true);
        }
    }
}
