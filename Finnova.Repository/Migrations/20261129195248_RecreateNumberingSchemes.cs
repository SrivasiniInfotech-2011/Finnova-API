using System;
using Finnova.Repository.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finnova.Repository.Migrations;

[DbContext(typeof(FinnovaDbContext))]
[Migration("20261129195248_RecreateNumberingSchemes")]
public partial class RecreateNumberingSchemes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "numbering_schemes");

        migrationBuilder.CreateTable(
            name: "numbering_schemes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                DocumentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                FormatTemplate = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Prefix = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                Suffix = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                SeqStart = table.Column<long>(type: "bigint", nullable: false),
                SeqIncrement = table.Column<int>(type: "int", nullable: false),
                SeqPadding = table.Column<int>(type: "int", nullable: false),
                ResetRule = table.Column<int>(type: "int", nullable: false),
                Scope = table.Column<int>(type: "int", nullable: false),
                ScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LineOfBusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CurrentValue = table.Column<long>(type: "bigint", nullable: false),
                PeriodKey = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_numbering_schemes", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_numbering_schemes_Code",
            table: "numbering_schemes",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_numbering_schemes_Name",
            table: "numbering_schemes",
            column: "Name");

        migrationBuilder.CreateIndex(
            name: "IX_numbering_schemes_DocumentType_Scope_ScopeId_LineOfBusinessId",
            table: "numbering_schemes",
            columns: new[] { "DocumentType", "Scope", "ScopeId", "LineOfBusinessId" },
            unique: true,
            filter: "[ScopeId] IS NOT NULL AND [LineOfBusinessId] IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "numbering_schemes");

        migrationBuilder.CreateTable(
            name: "numbering_schemes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                DocumentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                FormatTemplate = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Prefix = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                Suffix = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                SeqStart = table.Column<long>(type: "bigint", nullable: false),
                SeqIncrement = table.Column<int>(type: "int", nullable: false),
                SeqPadding = table.Column<int>(type: "int", nullable: false),
                ResetRule = table.Column<int>(type: "int", nullable: false),
                Scope = table.Column<int>(type: "int", nullable: false),
                ScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CurrentValue = table.Column<long>(type: "bigint", nullable: false),
                PeriodKey = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_numbering_schemes", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_numbering_schemes_Code",
            table: "numbering_schemes",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_numbering_schemes_Name",
            table: "numbering_schemes",
            column: "Name");

        migrationBuilder.CreateIndex(
            name: "IX_numbering_schemes_DocumentType_Scope_ScopeId",
            table: "numbering_schemes",
            columns: new[] { "DocumentType", "Scope", "ScopeId" },
            unique: true,
            filter: "[ScopeId] IS NOT NULL");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder)
    {
        new CurrentModelSnapshot().Build(modelBuilder);
    }

    private sealed class CurrentModelSnapshot : FinnovaDbContextModelSnapshot
    {
        public void Build(ModelBuilder modelBuilder) => BuildModel(modelBuilder);
    }
}
