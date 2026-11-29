using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finnova.Repository.Migrations
{
    /// <inheritdoc />
    public partial class AddChallanFeatureSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "JveSubmissionClaimExpiresAtUtc",
                table: "challans",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "JveSubmissionClaimId",
                table: "challans",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DepositBankBranch",
                table: "challan_routing_snapshots",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GlCode",
                table: "challan_routing_snapshots",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MicrCode",
                table: "challan_routing_snapshots",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SlCode",
                table: "challan_routing_snapshots",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "JveSubmissionClaimExpiresAtUtc",
                table: "challans");

            migrationBuilder.DropColumn(
                name: "JveSubmissionClaimId",
                table: "challans");

            migrationBuilder.DropColumn(
                name: "DepositBankBranch",
                table: "challan_routing_snapshots");

            migrationBuilder.DropColumn(
                name: "GlCode",
                table: "challan_routing_snapshots");

            migrationBuilder.DropColumn(
                name: "MicrCode",
                table: "challan_routing_snapshots");

            migrationBuilder.DropColumn(
                name: "SlCode",
                table: "challan_routing_snapshots");
        }
    }
}
