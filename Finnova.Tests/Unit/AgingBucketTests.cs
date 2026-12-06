using FsCheck;
using FsCheck.Xunit;
using Finnova.Models.Contracts.AgingBucket;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Service.AgingBucket.Commands.PublishAgingBucket;
using Finnova.Service.AgingBucket.Resolution;
using Finnova.Service.AgingBucket.Rules;
using Finnova.Repository.Interfaces;
using Finnova.Service.AgingBucket;
using Finnova.Tests.Infrastructure;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace Finnova.Tests.Unit;

public class AgingBucketTests
{
    private static readonly Guid Lob = Guid.NewGuid();
    private static readonly Guid Branch = Guid.NewGuid();

    private static PublishAgingBucketCommandHandler NewHandler(
        IAgingBucketRepository repo, BucketScopeMode mode = BucketScopeMode.Company)
    {
        var lob = new Mock<ILineOfBusinessReferencePort>();
        lob.Setup(p => p.ExistsActiveAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var branch = new Mock<IBranchReferencePort>();
        branch.Setup(p => p.ExistsActiveAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        return new PublishAgingBucketCommandHandler(repo, lob.Object, branch.Object,
            Options.Create(new AgingBucketOptions { ScopeMode = mode }));
    }

    [Theory]
    [InlineData(BucketScopeMode.Company, false, false, true)]
    [InlineData(BucketScopeMode.Company, true, false, false)]
    [InlineData(BucketScopeMode.Lob, true, false, true)]
    [InlineData(BucketScopeMode.Branch, false, true, true)]
    [InlineData(BucketScopeMode.LobBranch, true, true, true)]
    [InlineData(BucketScopeMode.LobBranch, false, true, false)]
    public void Scope_MustMatchMode(BucketScopeMode mode, bool hasLob, bool hasBranch, bool ok)
        => Assert.Equal(ok, AgingBucketRules.ValidateScope(mode, hasLob ? Lob : null, hasBranch ? Branch : null) is null);

    [Fact]
    public async Task Publish_KeepsVersionsPerScope_AndRejectsScopeOutsideMode()
    {
        var repo = new InMemoryAgingBucketRepository();
        var handler = NewHandler(repo, BucketScopeMode.Lob);

        var a = await handler.Handle(new(Lob, null, ValidDays(), ValidValues(), null, null, "admin-1"), CancellationToken.None);
        var b = await handler.Handle(new(Guid.NewGuid(), null, ValidDays(), ValidValues(), null, null, "admin-1"), CancellationToken.None);
        Assert.Equal(1, a.VersionNumber);
        Assert.Equal(1, b.VersionNumber);                                   // separate scope, own numbering
        Assert.Equal(2, (await repo.GetAllCurrentAsync(CancellationToken.None)).Count);

        await Assert.ThrowsAsync<FluentValidation.ValidationException>(() =>
            handler.Handle(new(null, null, ValidDays(), ValidValues(), null, null, "admin-1"), CancellationToken.None));
    }

    [Fact]
    public async Task Publish_RejectsSameCodeWithOtherCategoryInAnotherScope()
    {
        var repo = new InMemoryAgingBucketRepository();
        var handler = NewHandler(repo, BucketScopeMode.Lob);
        await handler.Handle(new(Lob, null, ValidDays(), ValidValues(), null, null, "admin-1"), CancellationToken.None);

        var clash = new List<AgingDaySlabDto> { new("B1", "Slab B1", 0, 999, BucketCategory.Legal) };   // B1 is Dlinq elsewhere
        await Assert.ThrowsAsync<FluentValidation.ValidationException>(() =>
            handler.Handle(new(Guid.NewGuid(), null, clash, ValidValues(), null, null, "admin-1"), CancellationToken.None));
    }

    [Fact]
    public void Resolver_PicksMostSpecificScope()
    {
        var company = ToConfig(new() { new("C1", "Company", 0, 999, BucketCategory.Dlinq) }, ValidValues());
        var lobOnly = ToConfig(new() { new("L1", "Lob", 0, 999, BucketCategory.Dlinq) }, ValidValues());
        lobOnly.LineOfBusinessId = Lob;
        var resolver = AgingBucketResolver.From(new[] { company, lobOnly });

        Assert.Equal("L1", resolver.Classify(Lob, Branch, 5, 10m)!.DaySlabCode);
        Assert.Equal("C1", resolver.Classify(Guid.NewGuid(), Branch, 5, 10m)!.DaySlabCode);
        Assert.Equal(new[] { "C1", "L1" }, resolver.AllDaySlabCodes.OrderBy(x => x));
        Assert.Null(AgingBucketResolver.From(Array.Empty<AgingBucketConfig>()).Classify(Lob, Branch, 5, 10m));
    }

    [Fact]
    public void Description_IsRequired()
    {
        var days = new List<AgingDaySlabDto> { new("B1", " ", 0, 999, BucketCategory.Dlinq) };
        Assert.Contains("Day slab 'B1' requires a description.", AgingBucketRules.Validate(days, ValidValues()));
    }
    private static List<AgingValueSlabDto> ValidValues() => new()
    {
        new(ValueSeverity.Low, 0, 10_000),
        new(ValueSeverity.Medium, 10_001, 50_000),
        new(ValueSeverity.High, 50_001, 200_000),
        new(ValueSeverity.VeryHigh, 200_001, null),
    };

    private static List<AgingDaySlabDto> ValidDays() => new()
    {
        new("B1", "Slab B1", 0, 30, BucketCategory.Dlinq),
        new("B2", "Slab B2", 31, 60, BucketCategory.Dlinq),
        new("B3", "Slab B3", 61, 999, BucketCategory.Legal),
    };

    private static AgingBucketConfig ToConfig(List<AgingDaySlabDto> days, List<AgingValueSlabDto> values) => new()
    {
        VersionNumber = 1, IsCurrent = true,
        DaySlabs = days.Select(d => new AgingDaySlab { Code = d.Code, Description = d.Description ?? d.Code, FromDay = d.FromDay, ToDay = d.ToDay, Category = d.Category }).ToList(),
        ValueSlabs = values.Select(v => new AgingValueSlab { Severity = v.Severity, FromValue = v.FromValue, ToValue = v.ToValue }).ToList(),
    };

    [Fact]
    public void ValidSet_HasNoErrors() => Assert.Empty(AgingBucketRules.Validate(ValidDays(), ValidValues()));

    [Fact]
    public void OverlappingDaySlab_IsRejectedWithNamedMessage()
    {
        var days = new List<AgingDaySlabDto> { new("B1", "Slab B1", 0, 30, BucketCategory.Dlinq), new("B2", "Slab B2", 25, 60, BucketCategory.Dlinq) };
        var errors = AgingBucketRules.Validate(days, ValidValues());
        Assert.Contains("Day range overlaps with existing slab (0-30)", errors);
    }

    [Fact]
    public void GapBetweenDaySlabs_IsRejected()
    {
        var days = new List<AgingDaySlabDto> { new("B1", "Slab B1", 0, 30, BucketCategory.Dlinq), new("B2", "Slab B2", 40, 60, BucketCategory.Dlinq) };
        Assert.Contains(AgingBucketRules.Validate(days, ValidValues()), e => e.Contains("gap") && e.Contains("31"));
    }

    [Fact]
    public void FirstSlabMustStartAtZero_AndMaxIs999()
    {
        var days = new List<AgingDaySlabDto> { new("B1", "Slab B1", 1, 1000, BucketCategory.Dlinq) };
        var errors = AgingBucketRules.Validate(days, ValidValues());
        Assert.Contains("The first day slab must start at day 0.", errors);
        Assert.Contains(errors, e => e.Contains("between 0 and 999"));
    }

    [Fact]
    public void FifthValueSlab_IsRejected()
    {
        var values = ValidValues();
        values.Add(new(ValueSeverity.VeryHigh, 300_000, null));
        Assert.Contains("Value Slabs must contain exactly 4 rows: Low, Medium, High, Very High",
            AgingBucketRules.Validate(ValidDays(), values));
    }

    [Fact]
    public void ValueSlabGapAndOpenEnd_AreChecked()
    {
        var values = ValidValues();
        values[1] = new(ValueSeverity.Medium, 10_005, 50_000);
        values[3] = new(ValueSeverity.VeryHigh, 200_001, 999_999);
        var errors = AgingBucketRules.Validate(ValidDays(), values);
        Assert.Contains(errors, e => e.Contains("Medium value slab must start at 10001"));
        Assert.Contains("The Very High value slab must not have a To Value.", errors);
    }

    [Fact]
    public void Snapshot_ClassifiesAndClampsPastLastSlab()
    {
        var snap = AgingBucketSnapshot.From(ToConfig(
            new() { new("B1", "Slab B1", 0, 30, BucketCategory.Dlinq), new("B2", "Slab B2", 31, 90, BucketCategory.Legal) }, ValidValues()));

        var a = snap.Classify(15, 5_000m)!;
        Assert.Equal("B1", a.DaySlabCode);
        Assert.Equal(ValueSeverity.Low, a.Severity);

        var b = snap.Classify(500, 250_000.75m)!;
        Assert.Equal("B2", b.DaySlabCode);          // clamped into the last slab
        Assert.Equal(ValueSeverity.VeryHigh, b.Severity);

        Assert.Null(snap.Classify(-1, 10m));
    }

    [Fact]
    public async Task Publish_SwitchesCurrent_AndRejectsStaleExpectedVersion()
    {
        var repo = new InMemoryAgingBucketRepository();
        var handler = NewHandler(repo);

        var v1 = await handler.Handle(new(null, null, ValidDays(), ValidValues(), null, "first", "admin-1"), CancellationToken.None);
        Assert.Equal(1, v1.VersionNumber);

        var v2 = await handler.Handle(new(null, null, ValidDays(), ValidValues(), 1, null, "admin-1"), CancellationToken.None);
        Assert.Equal(2, v2.VersionNumber);
        Assert.False((await repo.GetByVersionAsync(null, null, 1, CancellationToken.None))!.IsCurrent);

        await Assert.ThrowsAsync<AgingBucketConcurrencyException>(() =>
            handler.Handle(new(null, null, ValidDays(), ValidValues(), 1, null, "admin-1"), CancellationToken.None));
    }

    [Fact]
    public void Validator_ReportsEveryFailedRule()
    {
        var cmd = new PublishAgingBucketCommand(null, null,
            new List<AgingDaySlabDto> { new("b1", "Slab b1", 5, 3, BucketCategory.Dlinq) }, new List<AgingValueSlabDto>(), null, null, "admin-1");
        var result = new PublishAgingBucketCommandValidator().Validate(cmd);
        Assert.False(result.IsValid);
        Assert.True(result.Errors.Count >= 3);
    }

    // Feature: aging-bucket-parameter-master, Property 1: contiguous slabs validate and classify every day.
    [Property(MaxTest = 100)]
    public Property ContiguousSlabs_ValidateAndClassifyEveryDay(NonEmptyArray<byte> widths)
    {
        var days = new List<AgingDaySlabDto>();
        var from = 0;
        var i = 0;
        foreach (var w in widths.Get.Take(20))
        {
            var to = Math.Min(from + (w % 50), 999);
            days.Add(new($"B{i}", $"Slab {i++}", from, to, BucketCategory.Dlinq));
            if (to >= 999) break;
            from = to + 1;
        }

        if (AgingBucketRules.Validate(days, ValidValues()).Count != 0) return false.ToProperty();

        var snap = AgingBucketSnapshot.From(ToConfig(days, ValidValues()));
        var ok = Enumerable.Range(0, 1000).All(d =>
        {
            var c = snap.Classify(d, 0m);
            var expected = days.FirstOrDefault(s => d >= s.FromDay && d <= s.ToDay) ?? days[^1];
            return c is not null && c.DaySlabCode == expected.Code;
        });
        return ok.ToProperty();
    }
}
