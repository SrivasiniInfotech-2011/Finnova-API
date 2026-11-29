using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finnova.Repository.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerOnboarding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Customers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Accommodation = table.Column<string>(type: "nvarchar(240)", maxLength: 240, nullable: true),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConstitutionCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CustomerBusinessSubTypeCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CustomerBusinessTypeCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CustomerCode = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    CustomerPostingGroupCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CustomerTypeCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EmployerEconomicActivityCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    FifthName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    FinancialRequirement = table.Column<string>(type: "nvarchar(240)", maxLength: 240, nullable: true),
                    FirstName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    FourthName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    GLAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    GroupCode = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true),
                    IndustryCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: true),
                    IndustrySectorCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsCoApplicant = table.Column<bool>(type: "bit", nullable: false),
                    IsCustomer = table.Column<bool>(type: "bit", nullable: false),
                    IsGuarantor = table.Column<bool>(type: "bit", nullable: false),
                    IsRelatedParty = table.Column<bool>(type: "bit", nullable: true),
                    IsSeniorMember = table.Column<bool>(type: "bit", nullable: true),
                    IsVip = table.Column<bool>(type: "bit", nullable: true),
                    MaritalStatusCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    NationalityCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RelationCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SecondName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SixthName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SubSectorCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ThirdName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    TitleCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Customers", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Customers_CustomerCode",
                table: "Customers",
                column: "CustomerCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Customers_CompanyId_NationalityCode",
                table: "Customers",
                columns: new[] { "CompanyId", "NationalityCode" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Customers");
        }
    }
}
