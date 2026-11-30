using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Finnova.Repository.Migrations
{
    /// <inheritdoc />
    public partial class AddRoleCenterMaster : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "role_centers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_role_centers", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "role_centers",
                columns: new[] { "Id", "CreatedAt", "IsActive", "Name", "UpdatedAt" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0003-000000000001"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), true, "System Admin", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0003-000000000002"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), true, "Origination", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0003-000000000003"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), true, "Operations", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.CreateIndex(
                name: "IX_role_centers_Name",
                table: "role_centers",
                column: "Name",
                unique: true);

            migrationBuilder.Sql(
                @"INSERT INTO role_centers (Id, Name, IsActive, CreatedAt, UpdatedAt)
                  SELECT NEWID(), mapped.RoleCenterName, 1, SYSUTCDATETIME(), SYSUTCDATETIME()
                  FROM (
                      SELECT DISTINCT LTRIM(RTRIM(RoleCenterName)) AS RoleCenterName
                      FROM user_access_assignments
                      WHERE NULLIF(LTRIM(RTRIM(RoleCenterName)), '') IS NOT NULL
                          AND LTRIM(RTRIM(RoleCenterName)) <> 'ALL'
                  ) AS mapped
                  WHERE NOT EXISTS (
                      SELECT 1 FROM role_centers AS existing
                      WHERE existing.Name = mapped.RoleCenterName
                  )");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "role_centers");
        }
    }
}
