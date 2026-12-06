using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Finnova.Repository.Migrations
{
    /// <inheritdoc />
    public partial class SeedGlCurrencyLookups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "lookup_values",
                columns: new[] { "Id", "Code", "CreatedAt", "DisplayOrder", "IsActive", "IsSystemLocked", "LookupType", "Module", "UpdatedAt", "Value" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0001-000000000100"), "INR", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 1, true, true, "CURRENCY", "SystemAdmin", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Indian Rupee (INR)" },
                    { new Guid("00000000-0000-0000-0001-000000000101"), "USD", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 2, true, true, "CURRENCY", "SystemAdmin", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "US Dollar (USD)" },
                    { new Guid("00000000-0000-0000-0001-000000000102"), "EUR", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 3, true, true, "CURRENCY", "SystemAdmin", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Euro (EUR)" },
                    { new Guid("00000000-0000-0000-0001-000000000103"), "GBP", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 4, true, true, "CURRENCY", "SystemAdmin", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Pound Sterling (GBP)" },
                    { new Guid("00000000-0000-0000-0001-000000000104"), "JPY", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 5, true, true, "CURRENCY", "SystemAdmin", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Japanese Yen (JPY)" },
                    { new Guid("00000000-0000-0000-0001-000000000105"), "AED", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 6, true, true, "CURRENCY", "SystemAdmin", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "UAE Dirham (AED)" },
                    { new Guid("00000000-0000-0000-0001-000000000106"), "CAD", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 7, true, true, "CURRENCY", "SystemAdmin", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Canadian Dollar (CAD)" },
                    { new Guid("00000000-0000-0000-0001-000000000107"), "AUD", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 8, true, true, "CURRENCY", "SystemAdmin", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Australian Dollar (AUD)" },
                    { new Guid("00000000-0000-0000-0001-000000000108"), "SGD", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 9, true, true, "CURRENCY", "SystemAdmin", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Singapore Dollar (SGD)" },
                    { new Guid("00000000-0000-0000-0001-000000000109"), "CHF", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 10, true, true, "CURRENCY", "SystemAdmin", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Swiss Franc (CHF)" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000100"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000101"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000102"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000103"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000104"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000105"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000106"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000107"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000108"));

            migrationBuilder.DeleteData(
                table: "lookup_values",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000109"));
        }
    }
}
