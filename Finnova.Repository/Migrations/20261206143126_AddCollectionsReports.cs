using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Finnova.Repository.Migrations
{
    /// <inheritdoc />
    public partial class AddCollectionsReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cheque_return_events",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptDocNo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CustomerName = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InstrumentNo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    InstrumentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DraweeBankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DraweeBankName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,2)", nullable: false),
                    ReturnDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ReasonCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ReturnSequence = table.Column<int>(type: "int", nullable: false),
                    DebtCollectorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RecordedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cheque_return_events", x => x.Id);
                    table.ForeignKey(
                        name: "FK_cheque_return_events_receipts_ReceiptId",
                        column: x => x.ReceiptId,
                        principalTable: "receipts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "collections_od_snapshots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PeriodYear = table.Column<int>(type: "int", nullable: false),
                    PeriodMonth = table.Column<int>(type: "int", nullable: false),
                    DemandSourceKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    RunDate = table.Column<DateOnly>(type: "date", nullable: false),
                    AsOfDate = table.Column<DateOnly>(type: "date", nullable: false),
                    IsComplete = table.Column<bool>(type: "bit", nullable: false),
                    AccountCount = table.Column<int>(type: "int", nullable: false),
                    TotalOverdue = table.Column<decimal>(type: "decimal(19,2)", nullable: false),
                    BuiltAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    BuiltBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_collections_od_snapshots", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "report_schedules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ReportKey = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    FiltersJson = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    DatePreset = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Frequency = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TimeOfDay = table.Column<TimeOnly>(type: "time", nullable: false),
                    Formats = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    NextRunUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastRunUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_schedules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "collections_od_snapshot_rows",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SnapshotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountNumber = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CustomerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    OverdueSinceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CurrentDue = table.Column<decimal>(type: "decimal(19,2)", nullable: false),
                    OverdueAmount = table.Column<decimal>(type: "decimal(19,2)", nullable: false),
                    Odi = table.Column<decimal>(type: "decimal(19,2)", nullable: false),
                    OtherCharges = table.Column<decimal>(type: "decimal(19,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_collections_od_snapshot_rows", x => x.Id);
                    table.ForeignKey(
                        name: "FK_collections_od_snapshot_rows_collections_od_snapshots_SnapshotId",
                        column: x => x.SnapshotId,
                        principalTable: "collections_od_snapshots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "report_schedule_runs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduledForUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Trigger = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowCount = table.Column<int>(type: "int", nullable: false),
                    Formats = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    FailureReason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Actor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_schedule_runs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_report_schedule_runs_report_schedules_ScheduleId",
                        column: x => x.ScheduleId,
                        principalTable: "report_schedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "report_schedule_run_files",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Format = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Content = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_report_schedule_run_files", x => x.Id);
                    table.ForeignKey(
                        name: "FK_report_schedule_run_files_report_schedule_runs_RunId",
                        column: x => x.RunId,
                        principalTable: "report_schedule_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "programs",
                columns: new[] { "Id", "CreatedAt", "DisplayName", "IsActive", "Module", "ProgramName", "UpdatedAt" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0001-000000000032"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Collections Reports", true, "Collections", "CollectionsReport", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000033"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Cheque Return Entry", true, "Collections", "ChequeReturnEntry", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000034"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Collections Report Scheduler", true, "Collections", "CollectionsReportSchedule", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.CreateIndex(
                name: "IX_cheque_return_events_AccountId_InstrumentNo_DraweeBankId",
                table: "cheque_return_events",
                columns: new[] { "AccountId", "InstrumentNo", "DraweeBankId" });

            migrationBuilder.CreateIndex(
                name: "IX_cheque_return_events_ReceiptId_ReturnDate",
                table: "cheque_return_events",
                columns: new[] { "ReceiptId", "ReturnDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_cheque_return_events_ReturnDate_LineOfBusinessId_BranchId",
                table: "cheque_return_events",
                columns: new[] { "ReturnDate", "LineOfBusinessId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_collections_od_snapshot_rows_AccountId",
                table: "collections_od_snapshot_rows",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_collections_od_snapshot_rows_SnapshotId_BranchId",
                table: "collections_od_snapshot_rows",
                columns: new[] { "SnapshotId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_collections_od_snapshots_LineOfBusinessId_AsOfDate",
                table: "collections_od_snapshots",
                columns: new[] { "LineOfBusinessId", "AsOfDate" });

            migrationBuilder.CreateIndex(
                name: "IX_collections_od_snapshots_LineOfBusinessId_PeriodYear_PeriodMonth",
                table: "collections_od_snapshots",
                columns: new[] { "LineOfBusinessId", "PeriodYear", "PeriodMonth" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_report_schedule_run_files_RunId_Format",
                table: "report_schedule_run_files",
                columns: new[] { "RunId", "Format" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_report_schedule_runs_ScheduleId_ScheduledForUtc",
                table: "report_schedule_runs",
                columns: new[] { "ScheduleId", "ScheduledForUtc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_report_schedule_runs_ScheduleId_StartedAtUtc",
                table: "report_schedule_runs",
                columns: new[] { "ScheduleId", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_report_schedules_IsActive_NextRunUtc",
                table: "report_schedules",
                columns: new[] { "IsActive", "NextRunUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_report_schedules_Name",
                table: "report_schedules",
                column: "Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cheque_return_events");

            migrationBuilder.DropTable(
                name: "collections_od_snapshot_rows");

            migrationBuilder.DropTable(
                name: "report_schedule_run_files");

            migrationBuilder.DropTable(
                name: "collections_od_snapshots");

            migrationBuilder.DropTable(
                name: "report_schedule_runs");

            migrationBuilder.DropTable(
                name: "report_schedules");

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000032"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000033"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000034"));
        }
    }
}
