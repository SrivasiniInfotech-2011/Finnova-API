using FluentValidation;
using Finnova.Models.Contracts.ChallanRuleSets;

namespace Finnova.Service.ChallanRuleSet.Validation;

public sealed class CreateChallanRuleSetRequestValidator : AbstractValidator<CreateChallanRuleSetRequest>
{
    public CreateChallanRuleSetRequestValidator()
    {
        RuleFor(x => x.LineOfBusinessId).NotEmpty();
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.DepositBankCode).NotEmpty().MaximumLength(50);
        RuleFor(x => x.DraweeBankRows).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(100);
    }
}

public sealed class UpdateChallanRuleSetRequestValidator : AbstractValidator<UpdateChallanRuleSetRequest>
{
    public UpdateChallanRuleSetRequestValidator()
    {
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.DepositBankCode).NotEmpty().MaximumLength(50);
        RuleFor(x => x.DraweeBankRows).NotEmpty();
        RuleFor(x => x.ExpectedRuleVersion).GreaterThan(0);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(100);
    }
}