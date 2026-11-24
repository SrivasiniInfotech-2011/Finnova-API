using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finnova.Repository.Migrations
{
    /// <inheritdoc />
    public partial class AddReceiptProcessing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "fa_bank_accounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BankName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    BankBranch = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    AccountNumber = table.Column<string>(type: "nvarchar(34)", maxLength: 34, nullable: false),
                    MicrCode = table.Column<string>(type: "nvarchar(9)", maxLength: 9, nullable: false),
                    GlCode = table.Column<string>(type: "nvarchar(9)", maxLength: 9, nullable: false),
                    SlCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_fa_bank_accounts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "receipts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocNo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SequenceNumber = table.Column<long>(type: "bigint", nullable: true),
                    EntryMode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ReceiptType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    DocDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ValueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineOfBusinessName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    BranchName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    MarketingOfficerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MarketingOfficerName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Mode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ReceiptFrom = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    GlBased = table.Column<bool>(type: "bit", nullable: false),
                    TrRefNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CustomerName = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    DocAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AmountInWords = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    AuthorizedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    AuthorizedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_receipts", x => x.Id);
                    table.CheckConstraint("CK_receipts_doc_amount", "[DocAmount] > 0");
                    table.ForeignKey("FK_receipts_Customers_CustomerId", x => x.CustomerId, "Customers", "Id", onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "receipt_add_less",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineNo = table.Column<int>(type: "int", nullable: false),
                    LoanAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    VehicleOrMachineNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Kind = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    AccountDescription = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    GlAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GlAccountCode = table.Column<string>(type: "nvarchar(9)", maxLength: 9, nullable: false),
                    SlAccountCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_receipt_add_less", x => x.Id);
                    table.ForeignKey("FK_receipt_add_less_receipts_ReceiptId", x => x.ReceiptId, "receipts", "Id", onDelete: ReferentialAction.Cascade);
                    table.ForeignKey("FK_receipt_add_less_loan_accounts_LoanAccountId", x => x.LoanAccountId, "loan_accounts", "Id", onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "receipt_audit_entries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    DocNo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SequenceNumber = table.Column<long>(type: "bigint", nullable: true),
                    Actor = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ChangeSummary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_receipt_audit_entries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "receipt_bank_transfer_details",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FaBankAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BankName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    AccountNo = table.Column<string>(type: "nvarchar(34)", maxLength: 34, nullable: false),
                    MicrCode = table.Column<string>(type: "nvarchar(9)", maxLength: 9, nullable: false),
                    BankBranch = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    GlCode = table.Column<string>(type: "nvarchar(9)", maxLength: 9, nullable: false),
                    SlCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_receipt_bank_transfer_details", x => x.Id);
                    table.ForeignKey("FK_receipt_bank_transfer_details_receipts_ReceiptId", x => x.ReceiptId, "receipts", "Id", onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "receipt_cash_denominations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    FaceValue = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    Count = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_receipt_cash_denominations", x => x.Id);
                    table.ForeignKey("FK_receipt_cash_denominations_receipts_ReceiptId", x => x.ReceiptId, "receipts", "Id", onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "receipt_cheque_details",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InstrumentNo = table.Column<string>(type: "nchar(6)", maxLength: 6, fixedLength: true, nullable: false),
                    InstrumentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DraweeBankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DraweeBankCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DraweeBankName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    DraweeBranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DraweePlaceName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    PaymentGatewayRefNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AckNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_receipt_cheque_details", x => x.Id);
                    table.ForeignKey("FK_receipt_cheque_details_receipts_ReceiptId", x => x.ReceiptId, "receipts", "Id", onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "receipt_lines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineNo = table.Column<int>(type: "int", nullable: false),
                    LoanAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PrimeAccountNo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SubAccountNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    AccountDescription = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ComponentCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    CreditGlAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreditGlCode = table.Column<string>(type: "nvarchar(9)", maxLength: 9, nullable: false),
                    SlAccountCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_receipt_lines", x => x.Id);
                    table.ForeignKey("FK_receipt_lines_receipts_ReceiptId", x => x.ReceiptId, "receipts", "Id", onDelete: ReferentialAction.Cascade);
                    table.ForeignKey("FK_receipt_lines_loan_accounts_LoanAccountId", x => x.LoanAccountId, "loan_accounts", "Id", onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(name: "IX_receipts_ClientRequestId", table: "receipts", column: "ClientRequestId", unique: true);
            migrationBuilder.CreateIndex(name: "IX_receipts_ReceiptType_DocNo", table: "receipts", columns: new[] { "ReceiptType", "DocNo" }, unique: true);
            migrationBuilder.CreateIndex(name: "IX_receipts_BranchId_DocDate", table: "receipts", columns: new[] { "BranchId", "DocDate" });
            migrationBuilder.CreateIndex(name: "IX_receipts_CustomerCode", table: "receipts", column: "CustomerCode");
            migrationBuilder.CreateIndex(name: "IX_receipts_DocDate_CreatedAtUtc", table: "receipts", columns: new[] { "DocDate", "CreatedAtUtc" });
            migrationBuilder.CreateIndex(name: "IX_receipt_add_less_ReceiptId_LineNo", table: "receipt_add_less", columns: new[] { "ReceiptId", "LineNo" }, unique: true);
            migrationBuilder.CreateIndex(name: "IX_receipt_add_less_LoanAccountId", table: "receipt_add_less", column: "LoanAccountId");
            migrationBuilder.CreateIndex(name: "IX_receipt_audit_entries_ReceiptId_OccurredAtUtc", table: "receipt_audit_entries", columns: new[] { "ReceiptId", "OccurredAtUtc" });
            migrationBuilder.CreateIndex(name: "IX_receipt_bank_transfer_details_ReceiptId", table: "receipt_bank_transfer_details", column: "ReceiptId", unique: true);
            migrationBuilder.CreateIndex(name: "IX_receipt_cash_denominations_ReceiptId_Kind_FaceValue", table: "receipt_cash_denominations", columns: new[] { "ReceiptId", "Kind", "FaceValue" }, unique: true);
            migrationBuilder.CreateIndex(name: "IX_receipt_cheque_details_ReceiptId", table: "receipt_cheque_details", column: "ReceiptId", unique: true);
            migrationBuilder.CreateIndex(name: "IX_receipt_lines_ReceiptId_LineNo", table: "receipt_lines", columns: new[] { "ReceiptId", "LineNo" }, unique: true);
            migrationBuilder.CreateIndex(name: "IX_receipt_lines_LoanAccountId", table: "receipt_lines", column: "LoanAccountId");
            migrationBuilder.CreateIndex(name: "IX_fa_bank_accounts_BankName_AccountNumber", table: "fa_bank_accounts", columns: new[] { "BankName", "AccountNumber" }, unique: true);

            // Existing role rows are owned by the user-management model. This migration adds only
            // the two roles required by the receipt entry and read policies.
            migrationBuilder.InsertData(
                table: "app_roles",
                columns: new[] { "Id", "Name", "Description", "IsSystem", "CreatedAt" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0003-000000000005"), "Cashier", "Captures receipts at the branch counter.", true, new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0003-000000000006"), "BranchCollectionOfficer", "Captures collection receipts for branch customers.", true, new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc) }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "app_roles",
                keyColumn: "Id",
                keyValues: new object[]
                {
                    new Guid("00000000-0000-0000-0003-000000000005"),
                    new Guid("00000000-0000-0000-0003-000000000006")
                });

            migrationBuilder.DropTable(name: "receipt_add_less");
            migrationBuilder.DropTable(name: "receipt_audit_entries");
            migrationBuilder.DropTable(name: "receipt_bank_transfer_details");
            migrationBuilder.DropTable(name: "receipt_cash_denominations");
            migrationBuilder.DropTable(name: "receipt_cheque_details");
            migrationBuilder.DropTable(name: "receipt_lines");
            migrationBuilder.DropTable(name: "receipts");
            migrationBuilder.DropTable(name: "fa_bank_accounts");
        }
    }
}
