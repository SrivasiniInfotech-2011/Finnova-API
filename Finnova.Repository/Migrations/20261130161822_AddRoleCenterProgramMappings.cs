using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Finnova.Repository.Migrations
{
    /// <inheritdoc />
    public partial class AddRoleCenterProgramMappings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "role_center_programs",
                columns: table => new
                {
                    RoleCenterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProgramId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_role_center_programs", x => new { x.RoleCenterId, x.ProgramId });
                    table.ForeignKey(
                        name: "FK_role_center_programs_programs_ProgramId",
                        column: x => x.ProgramId,
                        principalTable: "programs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_role_center_programs_role_centers_RoleCenterId",
                        column: x => x.RoleCenterId,
                        principalTable: "role_centers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000004"),
                columns: new[] { "DisplayName", "ProgramName" },
                values: new object[] { "Document Numbering", "DocumentNumbering" });

            migrationBuilder.InsertData(
                table: "programs",
                columns: new[] { "Id", "CreatedAt", "DisplayName", "IsActive", "Module", "ProgramName", "UpdatedAt" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0001-000000000010"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Branch Master", true, "SystemAdmin", "BranchMaster", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000011"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Drawee Bank Master", true, "SystemAdmin", "DraweeBankMaster", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000012"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Asset Master", true, "SystemAdmin", "AssetMaster", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000013"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Document Master", true, "SystemAdmin", "DocumentMaster", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000014"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Customer Onboarding", true, "SystemAdmin", "CustomerOnboarding", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000015"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Identity Verification", true, "SystemAdmin", "IdentityVerification", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000016"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Challan Rule Creation", true, "SystemAdmin", "ChallanRuleCreation", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000017"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Application Processing", true, "Origination", "ApplicationProcessing", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000018"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Challan Generation", true, "Origination", "ChallanGeneration", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000019"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Demand Run", true, "Operations", "DemandRun", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000020"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Demand Generation Output", true, "Operations", "DemandGenerationOutput", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000021"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Demand Spooling", true, "Operations", "DemandSpooling", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000022"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Receipt Appropriation", true, "Operations", "ReceiptAppropriation", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000023"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Receipt Processing", true, "Operations", "ReceiptProcessing", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000024"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Receipt Authorization", true, "Operations", "ReceiptAuthorization", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0001-000000000025"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Receipts", true, "Operations", "Receipts", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.InsertData(
                table: "role_center_programs",
                columns: new[] { "ProgramId", "RoleCenterId" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0001-000000000001"), new Guid("00000000-0000-0000-0003-000000000001") },
                    { new Guid("00000000-0000-0000-0001-000000000002"), new Guid("00000000-0000-0000-0003-000000000001") },
                    { new Guid("00000000-0000-0000-0001-000000000003"), new Guid("00000000-0000-0000-0003-000000000001") },
                    { new Guid("00000000-0000-0000-0001-000000000004"), new Guid("00000000-0000-0000-0003-000000000001") },
                    { new Guid("00000000-0000-0000-0001-000000000005"), new Guid("00000000-0000-0000-0003-000000000001") },
                    { new Guid("00000000-0000-0000-0001-000000000006"), new Guid("00000000-0000-0000-0003-000000000001") },
                    { new Guid("00000000-0000-0000-0001-000000000007"), new Guid("00000000-0000-0000-0003-000000000001") },
                    { new Guid("00000000-0000-0000-0001-000000000009"), new Guid("00000000-0000-0000-0003-000000000001") },
                    { new Guid("00000000-0000-0000-0001-000000000010"), new Guid("00000000-0000-0000-0003-000000000001") },
                    { new Guid("00000000-0000-0000-0001-000000000011"), new Guid("00000000-0000-0000-0003-000000000001") },
                    { new Guid("00000000-0000-0000-0001-000000000012"), new Guid("00000000-0000-0000-0003-000000000001") },
                    { new Guid("00000000-0000-0000-0001-000000000013"), new Guid("00000000-0000-0000-0003-000000000001") },
                    { new Guid("00000000-0000-0000-0001-000000000014"), new Guid("00000000-0000-0000-0003-000000000001") },
                    { new Guid("00000000-0000-0000-0001-000000000015"), new Guid("00000000-0000-0000-0003-000000000001") },
                    { new Guid("00000000-0000-0000-0001-000000000016"), new Guid("00000000-0000-0000-0003-000000000001") },
                    { new Guid("00000000-0000-0000-0001-000000000017"), new Guid("00000000-0000-0000-0003-000000000002") },
                    { new Guid("00000000-0000-0000-0001-000000000018"), new Guid("00000000-0000-0000-0003-000000000002") },
                    { new Guid("00000000-0000-0000-0001-000000000019"), new Guid("00000000-0000-0000-0003-000000000003") },
                    { new Guid("00000000-0000-0000-0001-000000000020"), new Guid("00000000-0000-0000-0003-000000000003") },
                    { new Guid("00000000-0000-0000-0001-000000000021"), new Guid("00000000-0000-0000-0003-000000000003") },
                    { new Guid("00000000-0000-0000-0001-000000000022"), new Guid("00000000-0000-0000-0003-000000000003") },
                    { new Guid("00000000-0000-0000-0001-000000000023"), new Guid("00000000-0000-0000-0003-000000000003") },
                    { new Guid("00000000-0000-0000-0001-000000000024"), new Guid("00000000-0000-0000-0003-000000000003") },
                    { new Guid("00000000-0000-0000-0001-000000000025"), new Guid("00000000-0000-0000-0003-000000000003") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_role_center_programs_ProgramId",
                table: "role_center_programs",
                column: "ProgramId");

            migrationBuilder.Sql(
                @"UPDATE user_access_assignments
                  SET RoleCode = UPPER(CONCAT(RoleCenterName, 'DocumentNumbering'))
                  WHERE ProgramId = '00000000-0000-0000-0001-000000000004';

                  UPDATE programMapping
                  SET RoleCode = UPPER(CONCAT(groupRow.RoleCenterName, 'DocumentNumbering'))
                  FROM functional_group_functions AS programMapping
                  INNER JOIN functional_groups AS groupRow
                      ON groupRow.Id = programMapping.FunctionalGroupId
                  WHERE programMapping.ProgramId = '00000000-0000-0000-0001-000000000004';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                @"UPDATE user_access_assignments
                  SET RoleCode = UPPER(CONCAT(RoleCenterName, 'DocumentNumberControl'))
                  WHERE ProgramId = '00000000-0000-0000-0001-000000000004';

                  UPDATE programMapping
                  SET RoleCode = UPPER(CONCAT(groupRow.RoleCenterName, 'DocumentNumberControl'))
                  FROM functional_group_functions AS programMapping
                  INNER JOIN functional_groups AS groupRow
                      ON groupRow.Id = programMapping.FunctionalGroupId
                  WHERE programMapping.ProgramId = '00000000-0000-0000-0001-000000000004';");

            migrationBuilder.DropTable(
                name: "role_center_programs");

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000010"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000011"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000012"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000013"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000014"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000015"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000016"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000017"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000018"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000019"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000020"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000021"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000022"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000023"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000024"));

            migrationBuilder.DeleteData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000025"));

            migrationBuilder.UpdateData(
                table: "programs",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000004"),
                columns: new[] { "DisplayName", "ProgramName" },
                values: new object[] { "Document Number Control", "DocumentNumberControl" });
        }
    }
}
