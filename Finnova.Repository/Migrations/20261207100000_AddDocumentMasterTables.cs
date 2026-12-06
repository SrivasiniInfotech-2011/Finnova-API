using System;
using Finnova.Repository.Context;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finnova.Repository.Migrations
{
    /// <summary>
    /// Creates the Document Master tables that exist in the model snapshot but were never
    /// created by an earlier migration. The model snapshot is already correct, so no designer
    /// file is needed.
    /// </summary>
    [DbContext(typeof(FinnovaDbContext))]
    [Migration("20261207100000_AddDocumentMasterTables")]
    public partial class AddDocumentMasterTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "document_audit_entries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    OldValues = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NewValues = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Summary = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ChangedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ChangedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_document_audit_entries", x => x.Id));

            migrationBuilder.CreateTable(
                name: "document_master",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DocName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    DocShortName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DocCategory = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ApplicableEntity = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IsMandatory = table.Column<bool>(type: "bit", nullable: false),
                    HasExpiry = table.Column<bool>(type: "bit", nullable: false),
                    RequiresMasking = table.Column<bool>(type: "bit", nullable: false),
                    IsAadhaarDocument = table.Column<bool>(type: "bit", nullable: false),
                    ValidationEngine = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FormatRegex = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    MaskPattern = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    MaxFileSizeMb = table.Column<int>(type: "int", nullable: false),
                    AllowedMimeTypes = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    MakerId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CheckerId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    AuthorizedVersionNumber = table.Column<int>(type: "int", nullable: false),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PendingValuesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_document_master", x => x.Id));

            migrationBuilder.CreateTable(
                name: "document_applicability_rules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Constitution = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EntityRole = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IsMandatory = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_document_applicability_rules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_document_applicability_rules_document_master_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "document_master",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_document_applicability_rules_DocumentId_Constitution_EntityRole",
                table: "document_applicability_rules",
                columns: new[] { "DocumentId", "Constitution", "EntityRole" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_document_audit_entries_DocumentId_ChangedAtUtc",
                table: "document_audit_entries",
                columns: new[] { "DocumentId", "ChangedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_document_master_DocCode",
                table: "document_master",
                column: "DocCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_document_master_DocName",
                table: "document_master",
                column: "DocName");

            migrationBuilder.CreateIndex(
                name: "IX_document_master_Status_DocCategory",
                table: "document_master",
                columns: new[] { "Status", "DocCategory" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "document_applicability_rules");
            migrationBuilder.DropTable(name: "document_audit_entries");
            migrationBuilder.DropTable(name: "document_master");
        }
    }
}
