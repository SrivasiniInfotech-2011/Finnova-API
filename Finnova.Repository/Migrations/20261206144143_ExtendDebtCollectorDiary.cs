using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Finnova.Repository.Migrations
{
    /// <inheritdoc />
    public partial class ExtendDebtCollectorDiary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "debt_collector_remarks",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.CreateTable(
                name: "debt_collector_remark_edits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RemarkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DiaryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EditorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OldValuesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NewValuesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    EditedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_debt_collector_remark_edits", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "debt_collector_remark_images",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RemarkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DiaryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ContentHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    UploadedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UploadedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_debt_collector_remark_images", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "lookup_values",
                columns: new[] { "Id", "Code", "CreatedAt", "DisplayOrder", "IsActive", "IsSystemLocked", "LookupType", "Module", "UpdatedAt", "Value" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0001-000000000200"), "CRS", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 1, true, false, "DIARY_REMARK_TYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "CRS" },
                    { new Guid("00000000-0000-0000-0001-000000000201"), "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 2, true, false, "DIARY_REMARK_TYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Collections" },
                    { new Guid("00000000-0000-0000-0001-000000000202"), "Delinquency", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 3, true, false, "DIARY_REMARK_TYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Delinquency" },
                    { new Guid("00000000-0000-0000-0001-000000000203"), "General", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 4, true, false, "DIARY_REMARK_TYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "General" },
                    { new Guid("00000000-0000-0000-0001-000000000210"), "CRS.Query", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 1, true, false, "DIARY_REMARK_SUBTYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Query" },
                    { new Guid("00000000-0000-0000-0001-000000000211"), "CRS.Complaint", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 2, true, false, "DIARY_REMARK_SUBTYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Complaint" },
                    { new Guid("00000000-0000-0000-0001-000000000212"), "CRS.Request", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 3, true, false, "DIARY_REMARK_SUBTYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Request" },
                    { new Guid("00000000-0000-0000-0001-000000000213"), "CRS.Other", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 4, true, false, "DIARY_REMARK_SUBTYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Other" },
                    { new Guid("00000000-0000-0000-0001-000000000214"), "Collections.PTP", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 1, true, false, "DIARY_REMARK_SUBTYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "PTP" },
                    { new Guid("00000000-0000-0000-0001-000000000215"), "Collections.Call", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 2, true, false, "DIARY_REMARK_SUBTYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Call" },
                    { new Guid("00000000-0000-0000-0001-000000000216"), "Collections.Visit", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 3, true, false, "DIARY_REMARK_SUBTYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Visit" },
                    { new Guid("00000000-0000-0000-0001-000000000217"), "Collections.Notice", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 4, true, false, "DIARY_REMARK_SUBTYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Notice" },
                    { new Guid("00000000-0000-0000-0001-000000000218"), "Collections.Dispute", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 5, true, false, "DIARY_REMARK_SUBTYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Dispute" },
                    { new Guid("00000000-0000-0000-0001-000000000219"), "Collections.Other", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 6, true, false, "DIARY_REMARK_SUBTYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Other" },
                    { new Guid("00000000-0000-0000-0001-000000000220"), "Delinquency.Skip", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 1, true, false, "DIARY_REMARK_SUBTYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Skip" },
                    { new Guid("00000000-0000-0000-0001-000000000221"), "Delinquency.Repossession", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 2, true, false, "DIARY_REMARK_SUBTYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Repossession" },
                    { new Guid("00000000-0000-0000-0001-000000000222"), "Delinquency.Legal", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 3, true, false, "DIARY_REMARK_SUBTYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Legal" },
                    { new Guid("00000000-0000-0000-0001-000000000223"), "Delinquency.Other", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 4, true, false, "DIARY_REMARK_SUBTYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Other" },
                    { new Guid("00000000-0000-0000-0001-000000000224"), "General.Information", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 1, true, false, "DIARY_REMARK_SUBTYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Information" },
                    { new Guid("00000000-0000-0000-0001-000000000225"), "General.Other", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 2, true, false, "DIARY_REMARK_SUBTYPE", "Collections", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Other" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_remark_edits_DiaryId",
                table: "debt_collector_remark_edits",
                column: "DiaryId");

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_remark_edits_RemarkId_EditedAtUtc",
                table: "debt_collector_remark_edits",
                columns: new[] { "RemarkId", "EditedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_remark_images_DiaryId",
                table: "debt_collector_remark_images",
                column: "DiaryId");

            migrationBuilder.CreateIndex(
                name: "IX_debt_collector_remark_images_RemarkId_IsDeleted",
                table: "debt_collector_remark_images",
                columns: new[] { "RemarkId", "IsDeleted" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "debt_collector_remark_edits");

            migrationBuilder.DropTable(
                name: "debt_collector_remark_images");

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000200"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000201"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000202"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000203"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000210"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000211"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000212"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000213"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000214"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000215"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000216"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000217"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000218"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000219"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000220"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000221"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000222"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000223"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000224"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000225"));

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "debt_collector_remarks");
        }
    }
}
