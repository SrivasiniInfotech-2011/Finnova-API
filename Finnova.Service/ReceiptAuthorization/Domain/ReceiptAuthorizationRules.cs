using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Service.ReceiptAuthorization.Ports;

namespace Finnova.Service.ReceiptAuthorization.Domain;

public static class ReceiptAuthorizationRules
{
    public static WorkflowEvaluationResult AggregateThirdParty(bool thirdParty, IReadOnlyList<WorkflowEvaluationResult> lineResults)
    {
        if (lineResults.Count == 0) throw new ReceiptAuthorizationBusinessRuleException("Receipt has no account lines.", ReceiptAuthorizationRuleKeys.WorkflowConfigurationMissing);
        if (lineResults.Any(x => x.ConfigurationConflict)) throw new ReceiptAuthorizationBusinessRuleException("Workflow configuration is conflicting.", ReceiptAuthorizationRuleKeys.WorkflowConfigurationConflict);
        var required = lineResults.Any(x => x.AuthorizationRequired);
        var selected = lineResults.Where(x => x.AuthorizationRequired).OrderByDescending(x => x.Precedence ?? int.MinValue).FirstOrDefault() ?? lineResults[0];
        var reason = thirdParty && required ? "Complete Third-Party receipt requires authorization." : selected.EnglishReason;
        return selected with { AuthorizationRequired = required, EnglishReason = reason };
    }

    public static bool IsSelf(string makerId, string checkerId) =>
        !string.IsNullOrWhiteSpace(makerId) && string.Equals(makerId, checkerId, StringComparison.Ordinal);

    public static void EnsureCanDecide(AuthorizationDecision decision, PostingStatus postingStatus, string expectedVersion, string actualVersion)
    {
        if (decision != AuthorizationDecision.PendingAuthorization || postingStatus != PostingStatus.NotSubmitted || !string.Equals(expectedVersion, actualVersion, StringComparison.Ordinal))
            throw new ReceiptAuthorizationConflictException("The receipt was changed or already decided. Refresh and retry.", ReceiptAuthorizationRuleKeys.InvalidAuthorizationState);
    }

    public sealed record PrintGateResult(bool Allowed, string ReasonCode, string EnglishReason);

    public static PrintGateResult EvaluatePrint(AuthorizationDecision decision, PostingStatus postingStatus, Guid? journalId, bool sourceLinkMatches, bool integrityAlert, bool callerAllowed)
    {
        if (!callerAllowed) return new(false, "PRINT_SCOPE_DENIED", "You are not authorized to print this receipt.");
        if (integrityAlert) return new(false, "POSTING_INTEGRITY_ALERT", "Printing is locked because posting integrity could not be verified.");
        if (decision != AuthorizationDecision.Authorized) return new(false, "AUTHORIZATION_REQUIRED", "Regular printing is unavailable until the receipt is authorized.");
        if (postingStatus != PostingStatus.Posted) return new(false, "POSTING_NOT_COMPLETE", "Regular printing is unavailable until posting is complete.");
        if (!journalId.HasValue || !sourceLinkMatches) return new(false, "PRINTING_NOT_AVAILABLE", "Regular printing is unavailable because the journal link is incomplete.");
        return new(true, "PRINT_AVAILABLE", "Receipt is available for regular printing.");
    }
}