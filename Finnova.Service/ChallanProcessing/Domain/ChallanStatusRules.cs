using Finnova.Models.Domain.Enums;

namespace Finnova.Service.ChallanProcessing.Domain;

public static class ChallanStatusRules
{
    public static bool CanPrint(ChallanStatus status, ChallanPostingStatus postingStatus)
        => status == ChallanStatus.Approved
            && postingStatus is ChallanPostingStatus.Ready or ChallanPostingStatus.Processing or ChallanPostingStatus.Posted;

    public static bool IsReceiptLocked(ChallanStatus status)
        => status is ChallanStatus.PostingPending or ChallanStatus.Approved or ChallanStatus.PostingFailed;
}