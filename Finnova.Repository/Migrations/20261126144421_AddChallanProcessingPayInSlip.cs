using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finnova.Repository.Migrations
{
    /// <inheritdoc />
    public partial class AddChallanProcessingPayInSlip : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "challans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChallanNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepositBankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepositBankNameSnapshot = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ChallanDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TotalAmountInr = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    SelectedReceiptCount = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    PostingStatus = table.Column<int>(type: "int", nullable: false),
                    JveRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    JournalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PostingFailureCode = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PostingFailureMessage = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_challans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "challan_audit_entries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChallanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EventType = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    Operation = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Key = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Fingerprint = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ChallanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_challan_generation_idempotencies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "challan_receipts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChallanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AmountInr = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    InstrumentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ReceiptNumberSnapshot = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntityCustomerCodeSnapshot = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntityCustomerNameSnapshot = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DraweeBankSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LocationSnapshot = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false)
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
                    ChallanReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleSetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleVersion = table.Column<long>(type: "bigint", nullable: false),
                    MatchedDraweeBankKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UsedOthers = table.Column<bool>(type: "bit", nullable: false),
                    DepositBankAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepositBankCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    DepositBankName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AccountNumberSnapshot = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DraweeBankClearingGlReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ResolvedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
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

            migrationBuilder.CreateIndex(
                name: "IX_challans_ChallanNumber",
                table: "challans",
                column: "ChallanNumber",
                unique: true);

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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "challan_routing_snapshots");
            migrationBuilder.DropTable(name: "challan_audit_entries");
            migrationBuilder.DropTable(name: "challan_generation_idempotencies");
            migrationBuilder.DropTable(name: "challan_receipts");
            migrationBuilder.DropTable(name: "challans");
        }
    }
}
