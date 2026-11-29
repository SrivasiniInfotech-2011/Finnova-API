namespace Finnova.Models.Domain.Enums;

public enum ChallanStatus
{
    Draft = 0,
    PostingPending = 1,
    Approved = 2,
    PostingFailed = 3
}

public enum ChallanPostingStatus
{
    Ready = 0,
    Processing = 1,
    Posted = 2,
    Failed = 3,
    DeadLetter = 4
}
