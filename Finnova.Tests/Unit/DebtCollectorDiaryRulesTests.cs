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

    [Theory]
    [InlineData("Collections", "PTP", true)]
    [InlineData("Collections", "Unknown", false)]
    [InlineData("Nope", "PTP", false)]
    [InlineData(null, null, false)]
    public void RemarkTypeCatalogue(string? type, string? sub, bool expected)
        => Assert.Equal(expected, DiaryRules.IsValidType(type, sub));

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
}
