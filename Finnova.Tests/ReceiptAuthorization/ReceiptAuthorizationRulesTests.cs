using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Service.ReceiptAuthorization.Domain;
using Finnova.Service.ReceiptAuthorization.Ports;
using Xunit;

namespace Finnova.Tests.ReceiptAuthorization;

public sealed class ReceiptAuthorizationRulesTests
{
    [Fact]
    public void AggregateThirdParty_RequiresAuthorizationWhenAnyLineRequiresIt()
    {
        var result = ReceiptAuthorizationRules.AggregateThirdParty(true, new[]
        {
            new WorkflowEvaluationResult(false, null, null, 1, null, "line", "Not required", false),
            new WorkflowEvaluationResult(true, Guid.NewGuid(), "v2", 2, "cash", "line", "Required", false),
        });

        Assert.True(result.AuthorizationRequired);
        Assert.Equal("Complete Third-Party receipt requires authorization.", result.EnglishReason);
        Assert.Equal("v2", result.RuleVersion);
    }

    [Fact]
    public void EnsureCanDecide_RejectsStaleVersionAndNonPendingState()
    {
        var stale = Assert.Throws<ReceiptAuthorizationConflictException>(() =>
            ReceiptAuthorizationRules.EnsureCanDecide(AuthorizationDecision.PendingAuthorization, PostingStatus.NotSubmitted, "old", "new"));
        Assert.Equal(ReceiptAuthorizationRuleKeys.InvalidAuthorizationState, stale.Rule);

        var decided = Assert.Throws<ReceiptAuthorizationConflictException>(() =>
            ReceiptAuthorizationRules.EnsureCanDecide(AuthorizationDecision.Authorized, PostingStatus.PostingPending, "v1", "v1"));
        Assert.Equal(ReceiptAuthorizationRuleKeys.InvalidAuthorizationState, decided.Rule);
    }

    [Fact]
    public void EvaluatePrint_RequiresPostedJournalAndAuthorizedCaller()
    {
        var denied = ReceiptAuthorizationRules.EvaluatePrint(AuthorizationDecision.Authorized, PostingStatus.Posted,
            Guid.NewGuid(), true, false, false);
        Assert.False(denied.Allowed);
        Assert.Equal("PRINT_SCOPE_DENIED", denied.ReasonCode);

        var incomplete = ReceiptAuthorizationRules.EvaluatePrint(AuthorizationDecision.Authorized, PostingStatus.Posted,
            null, false, false, true);
        Assert.False(incomplete.Allowed);
        Assert.Equal("PRINTING_NOT_AVAILABLE", incomplete.ReasonCode);

        var allowed = ReceiptAuthorizationRules.EvaluatePrint(AuthorizationDecision.Authorized, PostingStatus.Posted,
            Guid.NewGuid(), true, false, true);
        Assert.True(allowed.Allowed);
        Assert.Equal("PRINT_AVAILABLE", allowed.ReasonCode);
    }

    [Fact]
    public void BranchRules_RejectMissingOrInactiveLevelFiveAccountBranch()
    {
        var lineId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var exception = Assert.Throws<ReceiptAuthorizationBusinessRuleException>(() => ReceiptBranchRules.Build(
            Guid.NewGuid(), Guid.NewGuid(), new[] { (lineId, accountId, 100m, "INSTALLMENT_INFLOW") },
            new[] { new AccountBranchContext(lineId, accountId, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "B1", false) },
            "2026-01-01"));

        Assert.Equal(ReceiptAuthorizationRuleKeys.AccountBranchUnresolved, exception.Rule);
    }
}
