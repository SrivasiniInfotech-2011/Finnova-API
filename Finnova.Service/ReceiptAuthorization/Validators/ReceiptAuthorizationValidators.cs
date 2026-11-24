using FluentValidation;
using Finnova.Models.Contracts.ReceiptAuthorization;

namespace Finnova.Service.ReceiptAuthorization.Validators;

public sealed class AuthorizeReceiptRequestValidator : AbstractValidator<AuthorizeReceiptRequest>
{
    public AuthorizeReceiptRequestValidator()
    {
        RuleFor(x => x.ClientRequestId).NotEmpty();
        RuleFor(x => x.ExpectedVersion).NotEmpty().MaximumLength(200);
        RuleFor(x => x.DecisionReason).MaximumLength(2000).When(x => x.DecisionReason is not null);
    }
}

public sealed class RejectReceiptRequestValidator : AbstractValidator<RejectReceiptRequest>
{
    public RejectReceiptRequestValidator()
    {
        RuleFor(x => x.ClientRequestId).NotEmpty();
        RuleFor(x => x.ExpectedVersion).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}

public sealed class ReceiptAuthorizationReviewFilterValidator : AbstractValidator<ReceiptAuthorizationReviewFilter>
{
    public ReceiptAuthorizationReviewFilterValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.DocDateTo).GreaterThanOrEqualTo(x => x.DocDateFrom!.Value).When(x => x.DocDateFrom.HasValue && x.DocDateTo.HasValue);
    }
}