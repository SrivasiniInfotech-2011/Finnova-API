using FluentValidation;
using Finnova.Service.AgingBucket.Rules;

namespace Finnova.Service.AgingBucket.Commands.PublishAgingBucket;

public class PublishAgingBucketCommandValidator : AbstractValidator<PublishAgingBucketCommand>
{
    public PublishAgingBucketCommandValidator()
    {
        RuleFor(x => x.ExpectedVersion).GreaterThanOrEqualTo(1).When(x => x.ExpectedVersion.HasValue)
            .WithMessage("Expected version must be 1 or greater.");
        RuleFor(x => x.Remarks).MaximumLength(500).WithMessage("Remarks must not exceed 500 characters.");
        RuleFor(x => x.ActingAdmin).NotEmpty();

        RuleFor(x => x).Custom((cmd, ctx) =>
        {
            foreach (var message in AgingBucketRules.Validate(cmd.DaySlabs, cmd.ValueSlabs))
                ctx.AddFailure("Slabs", message);
        });
    }
}
