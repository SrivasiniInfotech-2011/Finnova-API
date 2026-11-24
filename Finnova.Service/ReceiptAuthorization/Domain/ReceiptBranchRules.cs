using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Service.ReceiptAuthorization.Ports;

namespace Finnova.Service.ReceiptAuthorization.Domain;

public sealed record ReceiptLineBranchContext(Guid LineId, Guid LoanAccountId, Guid CompanyId, Guid CollectionBranchId, Guid AccountBranchId, ReceiptBranchRelationship Relationship, decimal Amount, string CurrencyCode, string ValueDate, string ComponentCode);

public static class ReceiptBranchRules
{
    public static IReadOnlyList<ReceiptLineBranchContext> Build(Guid companyId, Guid collectionBranchId, IReadOnlyList<(Guid LineId, Guid LoanAccountId, decimal Amount, string ComponentCode)> lines, IReadOnlyList<AccountBranchContext> branches, string valueDate)
    {
        var byAccount = branches.ToDictionary(x => x.LoanAccountId);
        return lines.Select(line =>
        {
            if (!byAccount.TryGetValue(line.LoanAccountId, out var branch) || branch.CompanyId != companyId || !branch.IsActiveLevelFive)
                throw new ReceiptAuthorizationBusinessRuleException("Account Branch is unresolved or invalid.", ReceiptAuthorizationRuleKeys.AccountBranchUnresolved);
            var relationship = collectionBranchId == branch.AccountBranchId ? ReceiptBranchRelationship.SameBranch : ReceiptBranchRelationship.InterBranch;
            return new ReceiptLineBranchContext(line.LineId, line.LoanAccountId, companyId, collectionBranchId, branch.AccountBranchId, relationship, decimal.Round(line.Amount, 2, MidpointRounding.AwayFromZero), "INR", valueDate, line.ComponentCode);
        }).ToArray();
    }

    public static void EnsureInterBranchConfiguration(InterBranchConfigurationResult result)
    {
        if (!result.Found || result.Ambiguous) throw new ReceiptAuthorizationBusinessRuleException("Inter-branch configuration is missing or ambiguous.", ReceiptAuthorizationRuleKeys.InterBranchConfigurationMissing);
    }
}