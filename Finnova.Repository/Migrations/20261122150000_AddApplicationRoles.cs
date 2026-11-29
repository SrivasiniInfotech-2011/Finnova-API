using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finnova.Repository.Migrations
{
    /// <summary>
    /// Adds the application-role catalog and its user assignment join table.
    /// This migration is intentionally independent of receipt and challan schema migrations.
    /// </summary>
    public partial class AddApplicationRoles : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "app_roles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_app_roles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "user_account_roles",
                columns: table => new
                {
                    UserAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AppRoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_account_roles", x => new { x.UserAccountId, x.AppRoleId });
                    table.ForeignKey(
                        name: "FK_user_account_roles_app_roles_AppRoleId",
                        column: x => x.AppRoleId,
                        principalTable: "app_roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_user_account_roles_user_accounts_UserAccountId",
                        column: x => x.UserAccountId,
                        principalTable: "user_accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_app_roles_Name",
                table: "app_roles",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_user_account_roles_AppRoleId",
                table: "user_account_roles",
                column: "AppRoleId");

            migrationBuilder.InsertData(
                table: "app_roles",
                columns: new[] { "Id", "Name", "Description", "IsSystem", "CreatedAt" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0003-000000000001"), "ApplicationProcessor", "Creates and processes applications; submits KYC resolution requests (maker).", true, new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0003-000000000002"), "AccountsViewer", "Read-only access to Loan Accounts.", true, new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0003-000000000003"), "AccountsOperator", "Operates the Account Creation queue and dead-letter recovery.", true, new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0003-000000000004"), "KycApprover", "Approves or rejects KYC resolution requests (checker).", true, new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0003-000000000005"), "Cashier", "Captures receipts at the branch counter.", true, new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0003-000000000006"), "BranchCollectionOfficer", "Captures collection receipts for branch customers.", true, new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc) }
                });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "app_roles",
                keyColumn: "Id",
                keyValues: new object[]
                {
                    new Guid("00000000-0000-0000-0003-000000000001"),
                    new Guid("00000000-0000-0000-0003-000000000002"),
                    new Guid("00000000-0000-0000-0003-000000000003"),
                    new Guid("00000000-0000-0000-0003-000000000004"),
                    new Guid("00000000-0000-0000-0003-000000000005"),
                    new Guid("00000000-0000-0000-0003-000000000006")
                });

            migrationBuilder.DropTable(name: "user_account_roles");
            migrationBuilder.DropTable(name: "app_roles");
        }
    }
}
