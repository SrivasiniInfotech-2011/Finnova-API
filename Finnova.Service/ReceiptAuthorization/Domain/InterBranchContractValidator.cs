using Finnova.Models.Domain.Exceptions;

namespace Finnova.Service.ReceiptAuthorization.Domain;

public static class InterBranchContractValidator
{
    public static void Validate(IReadOnlyList<ReceiptLineBranchContext> contexts, decimal receiptAmount)
    {
        if (contexts.Any(x => x.CurrencyCode != "INR" || decimal.Round(x.Amount, 2) != x.Amount || x.Amount <= 0m))
            throw new ReceiptAuthorizationBusinessRuleException("Inter-branch amounts must be positive INR values with two decimals.", ReceiptAuthorizationRuleKeys.InterBranchConfigurationMissing);
        if (contexts.Select(x => x.LineId).Distinct().Count() != contexts.Count)
            throw new ReceiptAuthorizationBusinessRuleException("Receipt line identity is not unique.", ReceiptAuthorizationRuleKeys.InterBranchConfigurationMissing);
        if (decimal.Round(contexts.Sum(x => x.Amount), 2) != decimal.Round(receiptAmount, 2))
            throw new ReceiptAuthorizationBusinessRuleException("Receipt line amounts do not equal the receipt amount.", ReceiptAuthorizationRuleKeys.InterBranchConfigurationMissing);
    }
}