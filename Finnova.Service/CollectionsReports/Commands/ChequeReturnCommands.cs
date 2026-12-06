using FluentValidation;
using Finnova.Models.Contracts.CollectionsReports;
using Finnova.Models.Domain.Entities;
using Finnova.Models.Domain.Enums;
using Finnova.Models.Domain.Exceptions;
using Finnova.Models.Domain.ValueObjects;
using Finnova.Repository.Interfaces;
using Finnova.Service.DemandProcessing.Ports;
using MediatR;

namespace Finnova.Service.CollectionsReports.Commands;

public sealed record RecordChequeReturnCommand(Guid ReceiptId, DateOnly ReturnDate, string ReasonCode, string? Remarks, string Actor)
    : IRequest<ChequeReturnResponse>;

public class RecordChequeReturnCommandValidator : AbstractValidator<RecordChequeReturnCommand>
{
    public RecordChequeReturnCommandValidator()
    {
        RuleFor(x => x.ReceiptId).NotEmpty().WithMessage("Receipt is required.");
        RuleFor(x => x.ReasonCode).Must(c => !string.IsNullOrWhiteSpace(c) && ChequeReturnReasons.All.ContainsKey(c.Trim()))
            .WithMessage("Return reason is not valid.");
        RuleFor(x => x.Remarks).MaximumLength(300).WithMessage("Remarks must not exceed 300 characters.");
        RuleFor(x => x.Actor).NotEmpty();
    }
}

/// <summary>R6: records a returned cheque and sets the existing Receipt.IsBounced flag in the same save. Posts no journal.</summary>
public class RecordChequeReturnCommandHandler(ICollectionsReportRepository repository, IClock clock)
    : IRequestHandler<RecordChequeReturnCommand, ChequeReturnResponse>
{
    public async Task<ChequeReturnResponse> Handle(RecordChequeReturnCommand request, CancellationToken ct)
    {
        var receipt = await repository.GetReceiptForReturnAsync(request.ReceiptId, ct)
                      ?? throw new CollectionsReportNotFoundException("Receipt was not found.");
        if (receipt.Mode != ReceiptMode.Cheque || receipt.Cheque is null)
            throw new CollectionsReportValidationException("Only a cheque receipt can be returned.");
        if (receipt.IsCancelled)
            throw new CollectionsReportValidationException("A cancelled receipt cannot be returned.");
        if (request.ReturnDate > ReportClock.Today(clock))
            throw new CollectionsReportValidationException("Return date cannot be in the future.");
        if (request.ReturnDate < receipt.DocDate)
            throw new CollectionsReportValidationException("Return date cannot be before the receipt date.");
        var line = receipt.Lines.OrderBy(l => l.LineNo).FirstOrDefault()
                   ?? throw new CollectionsReportValidationException("The receipt has no account line.");
        if (await repository.ChequeReturnExistsAsync(receipt.Id, request.ReturnDate, ct))
            throw new CollectionsReportConflictException("This cheque return is already recorded.");

        var prior = await repository.CountPriorChequeReturnsAsync(
            receipt.Id, line.LoanAccountId, receipt.Cheque.InstrumentNo, receipt.Cheque.DraweeBankId, ct);
        var collector = await repository.GetActiveCollectorOfAccountAsync(line.LoanAccountId, ct);

        var ev = new ChequeReturnEvent
        {
            ReceiptId = receipt.Id,
            ReceiptDocNo = receipt.DocNo,
            AccountId = line.LoanAccountId,
            AccountNumber = line.PrimeAccountNo,
            CustomerId = receipt.CustomerId,
            CustomerCode = receipt.CustomerCode,
            CustomerName = receipt.CustomerName,
            LineOfBusinessId = receipt.LineOfBusinessId,
            BranchId = receipt.BranchId,
            InstrumentNo = receipt.Cheque.InstrumentNo,
            InstrumentDate = receipt.Cheque.InstrumentDate,
            DraweeBankId = receipt.Cheque.DraweeBankId,
            DraweeBankName = receipt.Cheque.DraweeBankName,
            Amount = receipt.DocAmount,
            ReturnDate = request.ReturnDate,
            ReasonCode = request.ReasonCode.Trim(),
            Remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim(),
            ReturnSequence = prior + 1,
            DebtCollectorId = collector,
            RecordedBy = request.Actor,
            RecordedAtUtc = clock.UtcNow
        };
        repository.AddChequeReturn(ev);
        receipt.IsBounced = true;                 // read by Challan Processing and the DC Diary
        receipt.UpdatedAtUtc = clock.UtcNow;
        await repository.SaveChangesAsync(ct);

        return new ChequeReturnResponse(ev.Id, ev.ReceiptId, ev.ReceiptDocNo, ev.AccountId, ev.AccountNumber,
            ev.InstrumentNo, ev.ReturnDate, ev.ReasonCode, ev.ReturnSequence, ev.ReturnSequence == 1,
            ev.DebtCollectorId, ev.Amount);
    }
}
