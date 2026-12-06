using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Finnova.Models.Domain.Entities;

namespace Finnova.Repository.Configuration;

public class ScreenProgramConfiguration : IEntityTypeConfiguration<ScreenProgram>
{
    public void Configure(EntityTypeBuilder<ScreenProgram> builder)
    {
        builder.ToTable("programs");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ProgramName).IsRequired().HasMaxLength(100);
        builder.Property(x => x.DisplayName).IsRequired().HasMaxLength(150);
        builder.Property(x => x.Module).HasMaxLength(100);
        builder.Property(x => x.IsActive).IsRequired();

        // ProgramName is the stable screen key the UI resolves permissions against; it must be
        // unique. SQL Server's default case-insensitive collation backs the uniqueness rule.
        builder.HasIndex(x => x.ProgramName).IsUnique();

        // Deterministic seed (GUIDs + fixed timestamp) so migrations are reproducible.
        var seeded = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        builder.HasData(
            Seed(1, "LookupMaster", "Lookup Master", seeded),
            Seed(2, "NationalityMaster", "Nationality Master", seeded),
            Seed(3, "OrganizationHierarchy", "Organization Hierarchy", seeded),
            Seed(4, "DocumentNumbering", "Document Numbering", seeded),
            Seed(5, "CourtMaster", "Court Master", seeded),
            Seed(6, "EntityMaster", "Entity Master", seeded),
            Seed(7, "UserManagement", "User Management", seeded),
            Seed(8, "LocationMaster", "Location Master", seeded),
            Seed(9, "Organization", "Organization", seeded),
            Seed(10, "BranchMaster", "Branch Master", seeded),
            Seed(11, "DraweeBankMaster", "Drawee Bank Master", seeded),
            Seed(12, "AssetMaster", "Asset Master", seeded),
            Seed(13, "DocumentMaster", "Document Master", seeded),
            Seed(14, "CustomerOnboarding", "Customer Onboarding", seeded),
            Seed(15, "IdentityVerification", "Identity Verification", seeded),
            Seed(16, "ChallanRuleCreation", "Challan Rule Creation", seeded),
            Seed(17, "ApplicationProcessing", "Application Processing", seeded, "Origination"),
            Seed(18, "ChallanGeneration", "Challan Generation", seeded, "Origination"),
            Seed(19, "DemandRun", "Demand Run", seeded, "Operations"),
            Seed(20, "DemandGenerationOutput", "Demand Generation Output", seeded, "Operations"),
            Seed(21, "DemandSpooling", "Demand Spooling", seeded, "Operations"),
            Seed(22, "ReceiptAppropriation", "Receipt Appropriation", seeded, "Operations"),
            Seed(23, "ReceiptProcessing", "Receipt Processing", seeded, "Operations"),
            Seed(24, "ReceiptAuthorization", "Receipt Authorization", seeded, "Operations"),
            Seed(25, "Receipts", "Receipts", seeded, "Operations"),
            Seed(26, "AgingBucketMaster", "Aging Bucket Master", seeded, "Collections"),
            Seed(27, "DebtCollectorAllocationRule", "Debt Collector Allocation Rules", seeded, "Collections"),
            Seed(28, "DebtCollectorAssignment", "Debt Collector Assignments", seeded, "Collections"),
            Seed(29, "DebtCollectorMaster", "Debt Collector Master", seeded, "Collections"),
            Seed(30, "DebtCollectorTransfer", "Debt Collector Dues Reassignment", seeded, "Collections"),
            Seed(31, "DebtCollectorDiary", "Debt Collector Diary & Remarks", seeded, "Collections"),
            Seed(32, "CollectionsReport", "Collections Reports", seeded, "Collections"),
            Seed(33, "ChequeReturnEntry", "Cheque Return Entry", seeded, "Collections"),
            Seed(34, "CollectionsReportSchedule", "Collections Report Scheduler", seeded, "Collections"));
    }

    private static ScreenProgram Seed(
        int n, string programName, string displayName, DateTime at, string module = "SystemAdmin")
        => new()
        {
            Id = new Guid($"00000000-0000-0000-0001-0000000000{n:D2}"),
            ProgramName = programName,
            DisplayName = displayName,
            Module = module,
            IsActive = true,
            CreatedAt = at,
            UpdatedAt = at
        };
}
