using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.ValueObjects;
using FsCheck;
using FsCheck.Xunit;
using Xunit;

namespace Finnova.Tests.Unit;

public class DebtCollectorDiaryRulesTests
{
    private static readonly DateOnly Today = new(2026, 11, 10);

    [Theory]
    [InlineData("15557", 1, "15557-001")]
    [InlineData("15557", 2, "15557-002")]
    [InlineData("15557", 1000, "15557-1000")]
    public void FormatReference_AppendsThreeDigitSequence(string diary, int seq, string expected)
        => Assert.Equal(expected, DiaryRules.FormatReference(diary, seq));

    [Fact]
    public void SelfFollowUp_WithoutDate_IsRejected()
        => Assert.NotNull(DiaryRules.ValidateNextActionDate(RemarkActionType.SelfFollowUp, null, Today));

    [Fact]
    public void RemarksOnly_WithoutDate_IsAllowed()
        => Assert.Null(DiaryRules.ValidateNextActionDate(RemarkActionType.RemarksOnly, null, Today));

    [Fact]
    public void DateOnOrBeforeToday_GetsTheFutureDateMessage()
    {
        Assert.Equal("Next Action Date must be a future date",
            DiaryRules.ValidateNextActionDate(RemarkActionType.SelfFollowUp, Today, Today));
        Assert.Equal("Next Action Date must be a future date",
            DiaryRules.ValidateNextActionDate(RemarkActionType.AssignCall, Today.AddDays(-1), Today));
    }

    [Fact]
    public void FutureDate_IsAccepted()
        => Assert.Null(DiaryRules.ValidateNextActionDate(RemarkActionType.SelfFollowUp, new DateOnly(2026, 11, 20), Today));

    [Fact]
    public void EndBeforeStart_IsRejected()
        => Assert.NotNull(DiaryRules.ValidateStartEnd(Today.AddDays(5), Today.AddDays(2), Today));

    [Fact]
    public void DefaultCatalogue_IsTheFormerFixedList()
    {
        Assert.Equal(new[] { "CRS", "Collections", "Delinquency", "General" }, DiaryRules.DefaultCatalogue.Keys);
        Assert.Equal(new[] { "PTP", "Call", "Visit", "Notice", "Dispute", "Other" }, DiaryRules.DefaultCatalogue["Collections"]);
    }

    [Theory]
    [InlineData("Collections.PTP", "Collections", "PTP")]
    [InlineData("CRS.Other.Sub", "CRS", "Other.Sub")]
    public void SubTypeLookupCode_SplitsAtTheFirstDot(string code, string type, string sub)
    {
        Assert.Equal((type, sub), DiaryRules.SplitSubTypeLookupCode(code));
        Assert.Equal($"{type}.{sub}", DiaryRules.SubTypeLookupCode(type, sub));
    }

    [Theory]
    [InlineData("NoDot")]
    [InlineData(".Leading")]
    [InlineData("Trailing.")]
    public void SubTypeLookupCode_WithoutParentPart_IsNull(string code) => Assert.Null(DiaryRules.SplitSubTypeLookupCode(code));

    [Theory]
    [InlineData(RemarkTaskStatus.None, true)]
    [InlineData(RemarkTaskStatus.Pending, true)]
    [InlineData(RemarkTaskStatus.Closed, false)]
    [InlineData(RemarkTaskStatus.Reassigned, false)]
    public void OnlyTheAuthor_CanEdit_WhileTheTaskIsOpen(RemarkTaskStatus status, bool open)
    {
        var author = Guid.NewGuid();
        Assert.Equal(open, DiaryRules.CanEdit(author, author, status));
        Assert.False(DiaryRules.CanEdit(author, Guid.NewGuid(), status));
    }

    [Fact]
    public void Diff_ListsOnlyChangedFields()
    {
        var a = DiaryRules.Snapshot("Collections", "PTP", "old", RemarkVisibility.General, new DateOnly(2026, 11, 20));
        var b = DiaryRules.Snapshot("Collections", "Call", "old", RemarkVisibility.Confidential, new DateOnly(2026, 11, 20));
        var (o, n) = DiaryRules.Diff(a, b);
        Assert.Equal(new[] { "remarkSubType", "visibility" }, o.Keys.OrderBy(x => x));
        Assert.Equal("PTP", o["remarkSubType"]);
        Assert.Equal("Confidential", n["visibility"]);
    }

    private static readonly byte[] JpegHead = { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10 };
    private static readonly byte[] PngHead = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0 };

    [Fact]
    public void DetectImageType_ReadsTheMagicBytes()
    {
        Assert.Equal("image/jpeg", DiaryRules.DetectImageType(JpegHead));
        Assert.Equal("image/png", DiaryRules.DetectImageType(PngHead));
        Assert.Null(DiaryRules.DetectImageType(new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D }));   // PDF
        Assert.Null(DiaryRules.DetectImageType(Array.Empty<byte>()));
    }

    [Theory]
    [InlineData("image/jpeg", "image/jpeg")]
    [InlineData("IMAGE/JPG", "image/jpeg")]
    [InlineData("image/png", "image/png")]
    [InlineData("application/pdf", null)]
    [InlineData("image/gif", null)]
    [InlineData(null, null)]
    public void NormalizeImageContentType_AcceptsOnlyJpgAndPng(string? declared, string? expected)
        => Assert.Equal(expected, DiaryRules.NormalizeImageContentType(declared));

    [Theory]
    [InlineData("..\\..\\evil.png", "evil.png")]
    [InlineData("/etc/passwd", "passwd")]
    [InlineData("  ", "image")]
    [InlineData("a\u0001b.jpg", "ab.jpg")]
    public void SanitizeFileName_DropsPathsAndControlCharacters(string input, string expected)
        => Assert.Equal(expected, DiaryRules.SanitizeFileName(input));

    // Feature: debt-collector-diary-remarks, Property 1: a General remark is visible to everyone.
    [Property(MaxTest = 100)]
    public bool GeneralRemark_IsVisibleToAnyone(Guid sender, Guid? assignee, Guid actor)
        => DiaryRules.CanView(RemarkVisibility.General, sender, assignee, actor);

    // Feature: debt-collector-diary-remarks, Property 2: a Confidential remark is visible exactly to the sender and the assignee.
    [Property(MaxTest = 100)]
    public bool ConfidentialRemark_IsVisibleOnlyToSenderAndAssignee(Guid sender, Guid? assignee, Guid actor)
        => DiaryRules.CanView(RemarkVisibility.Confidential, sender, assignee, actor)
           == (actor == sender || actor == assignee);

    // Feature: debt-collector-diary-remarks, Property 3: a follow-up date is accepted exactly when it is after today.
    [Property(MaxTest = 100)]
    public bool FollowUpDate_AcceptedExactlyWhenFuture(int offsetDays, bool self)
    {
        var action = self ? RemarkActionType.SelfFollowUp : RemarkActionType.AssignCall;
        var date = Today.AddDays(offsetDays % 3000);
        return (DiaryRules.ValidateNextActionDate(action, date, Today) is null) == (date > Today);
    }

    // Feature: debt-collector-diary-remarks, Property 4: references are the diary number plus a zero padded sequence.
    [Property(MaxTest = 100)]
    public bool Reference_RoundTrips(PositiveInt diary, PositiveInt seq)
    {
        var reference = DiaryRules.FormatReference(diary.Get.ToString(), seq.Get);
        var parts = reference.Split('-');
        return parts.Length == 2 && parts[0] == diary.Get.ToString() && int.Parse(parts[1]) == seq.Get && parts[1].Length >= 3;
    }

    // Feature: debt-collector-diary-remarks, Property 5: a file name never contains a path separator or control character and is 1..200 long.
    [Property(MaxTest = 100)]
    public bool SanitizedFileName_IsSafe(string? name)
    {
        var s = DiaryRules.SanitizeFileName(name);
        return s.Length is >= 1 and <= 200 && !s.Contains('/') && !s.Contains('\\') && !s.Any(char.IsControl);
    }

    // Feature: debt-collector-diary-remarks, Property 6: only the author edits, and only while the task is open.
    [Property(MaxTest = 100)]
    public bool Edit_IsAllowedExactlyForTheAuthorOfAnOpenRemark(Guid sender, Guid actor, RemarkTaskStatus status)
        => DiaryRules.CanEdit(sender, actor, status)
           == (sender == actor && status is RemarkTaskStatus.None or RemarkTaskStatus.Pending);

    // Feature: debt-collector-diary-remarks, Property 7: the diff of a snapshot with itself is empty, and old/new keys match.
    [Property(MaxTest = 100)]
    public bool Diff_IsEmptyForEqualSnapshots_AndKeysMatchOtherwise(string? c1, string? c2, int offset)
    {
        DateOnly? d(int o) => o % 2 == 0 ? null : Today.AddDays(o % 100);
        var a = DiaryRules.Snapshot("T", "S", c1 ?? "", RemarkVisibility.General, d(offset));
        var same = DiaryRules.Diff(a, DiaryRules.Snapshot("T", "S", c1 ?? "", RemarkVisibility.General, d(offset)));
        var other = DiaryRules.Diff(a, DiaryRules.Snapshot("T", "S", c2 ?? "", RemarkVisibility.General, d(offset)));
        return same.Old.Count == 0 && same.New.Count == 0
               && other.Old.Keys.OrderBy(k => k).SequenceEqual(other.New.Keys.OrderBy(k => k))
               && (other.New.Count == 0) == string.Equals(c1 ?? "", c2 ?? "", StringComparison.Ordinal);
    }

    // Feature: debt-collector-diary-remarks, Property 8: bytes that do not start with a jpg or png signature are never accepted as images.
    [Property(MaxTest = 100)]
    public bool RandomBytes_AreAcceptedOnlyWithASignature(byte[] bytes)
    {
        var detected = DiaryRules.DetectImageType(bytes ?? Array.Empty<byte>());
        var b = bytes ?? Array.Empty<byte>();
        var jpeg = b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF;
        var png = b.Length >= 8 && b.Take(8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        return detected is not null == (jpeg || png);
    }
}
