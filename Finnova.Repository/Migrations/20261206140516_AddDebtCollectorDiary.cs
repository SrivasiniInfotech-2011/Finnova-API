using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finnova.Repository.Migrations
{
    /// <inheritdoc />
    public partial class AddDebtCollectorDiary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "debt_collector_diaries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DiaryNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CustomerName = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastRemarkSequence = table.Column<int>(type: "int", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_debt_collector_diaries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "debt_collector_remark_events",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RemarkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DiaryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ToUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_debt_collector_remark_events", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "debt_collector_remarks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DiaryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    ReferenceNumber = table.Column<string>(type: "nvarchar(110)", maxLength: 110, nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RemarkType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    RemarkSubType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Comments = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ActionType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Visibility = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SenderUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedBranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssignedUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NextActionStartDate = table.Column<DateOnly>(type: "date", nullable: true),
                    NextActionEndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    NextActionDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ChequeNumber = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ParentRemarkId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TaskStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ClosedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ClosedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_debt_collector_remarks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_debt_collector_remarks_debt_collector_diaries_DiaryId",
                        column: x => x.DiaryId,
                        principalTable: "debt_collector_diaries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "programs",
                columns: new[] { "Id", "CreatedAt", "DisplayName", "IsActive", "Module", "ProgramName", "UpdatedAt" },
                values: new object[] { new Guid("00000000-0000-0000-0001-000000000031"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Debt Collector Diary & Remarks", true, "Collections", "DebtCollectorDiary", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) });

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_diaries_AccountId",
                table: "debt_collector_diaries",
                column: "AccountId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_diaries_AccountNumber",
                table: "debt_collector_diaries",
                column: "AccountNumber");

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_diaries_DiaryNumber",
                table: "debt_collector_diaries",
                column: "DiaryNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_remark_events_DiaryId",
                table: "debt_collector_remark_events",
                column: "DiaryId");

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_remark_events_RemarkId_OccurredAtUtc",
                table: "debt_collector_remark_events",
                columns: new[] { "RemarkId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_remarks_AccountId",
                table: "debt_collector_remarks",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_remarks_AssignedUserId_TaskStatus_NextActionDate",
                table: "debt_collector_remarks",
                columns: new[] { "AssignedUserId", "TaskStatus", "NextActionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_remarks_DiaryId_Sequence",
                table: "debt_collector_remarks",
                columns: new[] { "DiaryId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_remarks_ReferenceNumber",
                table: "debt_collector_remarks",
                column: "ReferenceNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_remarks_SenderUserId_CreatedAtUtc",
                table: "debt_collector_remarks",
                columns: new[] { "SenderUserId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_remarks_SenderUserId_IdempotencyKey",
                table: "debt_collector_remarks",
                columns: new[] { "SenderUserId", "IdempotencyKey" },
                unique: true,
                filter: "[IdempotencyKey] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "debt_collector_remark_events");

            migrationBuilder.DropTable(
                name: "debt_collector_remarks");

            migrationBuilder.DropTable(
                name: "debt_collector_diaries");

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000031"));
        }
    }
}
