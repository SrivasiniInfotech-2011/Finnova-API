using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.ValueObjects;

namespace Finnova.Repository.Configuration;

public class LookupValueConfiguration : IEntityTypeConfiguration<LookupValue>
{
    // Deterministic seed date (HasData requires static values).
    private static readonly DateTime SeedDate = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    // Deterministic GUIDs for the seed rows so migrations stay stable.
    private static Guid Id(int n) => new($"00000000-0000-0000-0001-{n:D12}");

    public void Configure(EntityTypeBuilder<LookupValue> builder)
    {
        builder.ToTable("lookup_values");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Module).IsRequired().HasMaxLength(50);
        builder.Property(x => x.LookupType).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(50);
        builder.Property(x => x.Value).IsRequired().HasMaxLength(200);
        builder.Property(x => x.DisplayOrder).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.IsSystemLocked).IsRequired();

        // Uniqueness of Code within Module + Lookup Type scope (R2.8, R5.3).
        builder.HasIndex(x => new { x.Module, x.LookupType, x.Code }).IsUnique();

        // Query path: filter by module/type/active then order by DisplayOrder (R4, R6).
        builder.HasIndex(x => new { x.Module, x.LookupType, x.IsActive, x.DisplayOrder });

        builder.HasData(SeedData());
    }

    private static IEnumerable<LookupValue> SeedData()
    {
        LookupValue V(int id, string module, string type, string code, string value,
            int order, bool active = true, bool locked = false) => new()
        {
            Id = Id(id),
            Module = module,
            LookupType = type,
            Code = code,
            Value = value,
            DisplayOrder = order,
            IsActive = active,
            IsSystemLocked = locked,
            CreatedAt = SeedDate,
            UpdatedAt = SeedDate,
        };

        return DiaryRemarkSeed((id, m, t, c, val, o) => V(id, m, t, c, val, o)).Concat(new[]
        {
            // A System-Locked set demonstrating R3 protection (TC-LKP-02).
            V(1, "SystemAdmin", "SYS_TXN_TYPE", "DEBIT", "Debit", 1, locked: true),
            V(2, "SystemAdmin", "SYS_TXN_TYPE", "CREDIT", "Credit", 2, locked: true),

            // MARITAL_STATUS set under Origination (TC-LKP-01 scope). "WID" is added by the test.
            V(3, "Origination", "MARITAL_STATUS", "SIN", "Single", 1),
            V(4, "Origination", "MARITAL_STATUS", "MAR", "Married", 2),
            V(5, "Origination", "MARITAL_STATUS", "DIV", "Divorced", 3),

            // GL currency catalogue. Lookup IDs are persisted as GL CurrencyId values.
            V(100, "SystemAdmin", "CURRENCY", "INR", "Indian Rupee (INR)", 1, locked: true),
            V(101, "SystemAdmin", "CURRENCY", "USD", "US Dollar (USD)", 2, locked: true),
            V(102, "SystemAdmin", "CURRENCY", "EUR", "Euro (EUR)", 3, locked: true),
            V(103, "SystemAdmin", "CURRENCY", "GBP", "Pound Sterling (GBP)", 4, locked: true),
            V(104, "SystemAdmin", "CURRENCY", "JPY", "Japanese Yen (JPY)", 5, locked: true),
            V(105, "SystemAdmin", "CURRENCY", "AED", "UAE Dirham (AED)", 6, locked: true),
            V(106, "SystemAdmin", "CURRENCY", "CAD", "Canadian Dollar (CAD)", 7, locked: true),
            V(107, "SystemAdmin", "CURRENCY", "AUD", "Australian Dollar (AUD)", 8, locked: true),
            V(108, "SystemAdmin", "CURRENCY", "SGD", "Singapore Dollar (SGD)", 9, locked: true),
            V(109, "SystemAdmin", "CURRENCY", "CHF", "Swiss Franc (CHF)", 10, locked: true),
        });
    }

    // Debt Collector Diary remark types (ids 200..203) and sub-types (ids 210..), not system locked so administrators can
    // extend them. A sub-type code is "{TypeCode}.{SubTypeCode}" (FINNOVA-70, assumption A17).
    private static IEnumerable<LookupValue> DiaryRemarkSeed(
        Func<int, string, string, string, string, int, LookupValue> v)
    {
        var typeOrder = 0;
        var subId = 210;
        foreach (var (type, subs) in DiaryRules.DefaultCatalogue)
        {
            typeOrder++;
            yield return v(199 + typeOrder, DiaryRules.LookupModule, DiaryRules.TypeLookupType, type, type, typeOrder);
            var subOrder = 0;
            foreach (var sub in subs)
                yield return v(subId++, DiaryRules.LookupModule, DiaryRules.SubTypeLookupType, DiaryRules.SubTypeLookupCode(type, sub), sub, ++subOrder);
        }
    }
}
