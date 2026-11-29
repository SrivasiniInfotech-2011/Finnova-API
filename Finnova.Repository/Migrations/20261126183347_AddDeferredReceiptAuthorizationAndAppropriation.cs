using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finnova.Repository.Migrations
{
    /// <inheritdoc />
    public partial class AddDeferredReceiptAuthorizationAndAppropriation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "appropriation_audit_entries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptAppropriationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Mode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Actor = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DueAllocationTotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AdvanceAccountAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ResidualAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RuleVersion = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ResolverContractVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    MatchedLineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UsedGlobalFallback = table.Column<bool>(type: "bit", nullable: true),
                    RuleEvidenceJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_appropriation_audit_entries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "appropriation_rule_audit_entries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Operation = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Actor = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NormalizedRequestHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_appropriation_rule_audit_entries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "appropriation_rule_idempotency",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Operation = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    NormalizedRequestHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    RuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_appropriation_rule_idempotency", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "appropriation_rule_versions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Direction = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FullDue = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NormalizedRequestHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ActivatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeactivatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_appropriation_rule_versions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "receipt_appropriations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Mode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ReceiptAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DueAllocationTotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AdvanceAccountAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ResidualAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RuleVersion = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RuleDirection = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    FullDue = table.Column<bool>(type: "bit", nullable: true),
                    ResolverContractVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    MatchedLineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UsedGlobalFallback = table.Column<bool>(type: "bit", nullable: true),
                    RuleEvidenceJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    ConfirmedBy = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConfirmedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_receipt_appropriations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "receipt_authorization_audit_entries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EntryKind = table.Column<int>(type: "int", nullable: false),
                    PriorAuthorizationDecision = table.Column<int>(type: "int", nullable: true),
                    NewAuthorizationDecision = table.Column<int>(type: "int", nullable: true),
                    PriorPostingStatus = table.Column<int>(type: "int", nullable: true),
                    NewPostingStatus = table.Column<int>(type: "int", nullable: true),
                    MakerUserId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CheckerUserId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpectedVersion = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ClientRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CorrelationId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PostingRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CanonicalJournalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SafeOutcomeCode = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ChangeSummary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_receipt_authorization_audit_entries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "receipt_authorization_requests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<int>(type: "int", nullable: false),
                    ExpectedVersion = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    RequestHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    OutcomeStatus = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AuthorizationDecision = table.Column<int>(type: "int", nullable: false),
                    PostingStatus = table.Column<int>(type: "int", nullable: false),
                    PostingRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AuditEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResponseSnapshotJson = table.Column<string>(type: "nvarchar(max)", maxLength: 16000, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_receipt_authorization_requests", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "appropriation_rule_details",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SequenceNumber = table.Column<int>(type: "int", nullable: false),
                    DueType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CashFlowDueTypeCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Percentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_appropriation_rule_details", x => x.Id);
                    table.ForeignKey(
                        name: "FK_appropriation_rule_details_appropriation_rule_versions_RuleVersionId",
                        column: x => x.RuleVersionId,
                        principalTable: "appropriation_rule_versions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "advance_account_allocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptAppropriationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdvanceAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_advance_account_allocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_advance_account_allocations_receipt_appropriations_ReceiptAppropriationId",
                        column: x => x.ReceiptAppropriationId,
                        principalTable: "receipt_appropriations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "receipt_allocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptAppropriationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PendingDueId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CashFlowDueType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    AllocatedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    OutstandingAmountAtConfirm = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RuleDetailId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RuleOrder = table.Column<int>(type: "int", nullable: true),
                    TargetAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    DueRowVersionAtConfirm = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_receipt_allocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_receipt_allocations_receipt_appropriations_ReceiptAppropriationId",
                        column: x => x.ReceiptAppropriationId,
                        principalTable: "receipt_appropriations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_advance_account_allocations_ReceiptAppropriationId",
                table: "advance_account_allocations",
                column: "ReceiptAppropriationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_appropriation_audit_entries_ClientRequestId",
                table: "appropriation_audit_entries",
                column: "ClientRequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_appropriation_audit_entries_ReceiptAppropriationId",
                table: "appropriation_audit_entries",
                column: "ReceiptAppropriationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_appropriation_rule_audit_entries_RuleVersionId",
                table: "appropriation_rule_audit_entries",
                column: "RuleVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_appropriation_rule_details_RuleVersionId_DueType",
                table: "appropriation_rule_details",
                columns: new[] { "RuleVersionId", "DueType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_appropriation_rule_details_RuleVersionId_SequenceNumber",
                table: "appropriation_rule_details",
                columns: new[] { "RuleVersionId", "SequenceNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_appropriation_rule_idempotency_IdempotencyKey",
                table: "appropriation_rule_idempotency",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_appropriation_rule_versions_CompanyId_LineOfBusinessId_IsActive",
                table: "appropriation_rule_versions",
                columns: new[] { "CompanyId", "LineOfBusinessId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_appropriation_rule_versions_IdempotencyKey",
                table: "appropriation_rule_versions",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_receipt_allocations_ReceiptAppropriationId_PendingDueId",
                table: "receipt_allocations",
                columns: new[] { "ReceiptAppropriationId", "PendingDueId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_receipt_appropriations_ClientRequestId",
                table: "receipt_appropriations",
                column: "ClientRequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_receipt_appropriations_ReceiptId",
                table: "receipt_appropriations",
                column: "ReceiptId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_receipt_authorization_audit_entries_PostingRequestId",
                table: "receipt_authorization_audit_entries",
                column: "PostingRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_receipt_authorization_audit_entries_ReceiptId_OccurredAtUtc_Id",
                table: "receipt_authorization_audit_entries",
                columns: new[] { "ReceiptId", "OccurredAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_receipt_authorization_requests_ClientRequestId",
                table: "receipt_authorization_requests",
                column: "ClientRequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_receipt_authorization_requests_ReceiptId_Action_ExpectedVersion",
                table: "receipt_authorization_requests",
                columns: new[] { "ReceiptId", "Action", "ExpectedVersion" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "advance_account_allocations");

            migrationBuilder.DropTable(
                name: "appropriation_audit_entries");

            migrationBuilder.DropTable(
                name: "appropriation_rule_audit_entries");

            migrationBuilder.DropTable(
                name: "appropriation_rule_details");

            migrationBuilder.DropTable(
                name: "appropriation_rule_idempotency");

            migrationBuilder.DropTable(
                name: "receipt_allocations");

            migrationBuilder.DropTable(
                name: "receipt_authorization_audit_entries");

            migrationBuilder.DropTable(
                name: "receipt_authorization_requests");

            migrationBuilder.DropTable(
                name: "appropriation_rule_versions");

            migrationBuilder.DropTable(
                name: "receipt_appropriations");
        }
    }
}
