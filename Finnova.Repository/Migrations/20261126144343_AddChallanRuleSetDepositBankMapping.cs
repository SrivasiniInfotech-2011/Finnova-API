using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finnova.Repository.Migrations
{
    /// <inheritdoc />
    public partial class AddChallanRuleSetDepositBankMapping : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "challan_rule_sets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepositBankCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DepositBankAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepositBankNameSnapshot = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AccountNumberSnapshot = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DepositBankBranchSnapshot = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    MicrCodeSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    GlCodeSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SlCodeSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Lifecycle = table.Column<int>(type: "int", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    RunningRuleVersion = table.Column<long>(type: "bigint", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_challan_rule_sets", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "challan_rule_set_audit_entries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChallanRuleSetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MappingRowId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Operation = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    BeforeSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AfterSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ChangedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ChangedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    Operation = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RequestFingerprint = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ResultJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_challan_rule_set_idempotencies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "challan_rule_set_drawee_bank_rows",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChallanRuleSetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DraweeBankKey = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IsOthers = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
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

            migrationBuilder.CreateIndex(
                name: "IX_challan_rule_sets_LineOfBusinessId_BranchId_DepositBankCode",
                table: "challan_rule_sets",
                columns: new[] { "LineOfBusinessId", "BranchId", "DepositBankCode" },
                unique: true,
                filter: "[Lifecycle] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_challan_rule_set_audit_entries_ChallanRuleSetId_ChangedAtUtc_Id",
                table: "challan_rule_set_audit_entries",
                columns: new[] { "ChallanRuleSetId", "ChangedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_challan_rule_set_idempotencies_Operation_Key",
                table: "challan_rule_set_idempotencies",
                columns: new[] { "Operation", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_challan_rule_set_drawee_bank_rows_ChallanRuleSetId_DraweeBankKey_IsActive",
                table: "challan_rule_set_drawee_bank_rows",
                columns: new[] { "ChallanRuleSetId", "DraweeBankKey", "IsActive" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "challan_rule_set_drawee_bank_rows");
            migrationBuilder.DropTable(name: "challan_rule_set_audit_entries");
            migrationBuilder.DropTable(name: "challan_rule_set_idempotencies");
            migrationBuilder.DropTable(name: "challan_rule_sets");
        }
    }
}
