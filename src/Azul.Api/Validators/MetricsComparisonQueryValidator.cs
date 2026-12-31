using Azul.Api.DTOs.Metrics;
using FluentValidation;

namespace Azul.Api.Validators;

public class MetricsComparisonQueryValidator : AbstractValidator<MetricsComparisonQuery>
{
    public MetricsComparisonQueryValidator()
    {
        RuleFor(x => x.Since)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Since is required.")
            .Must(since => since < DateTimeOffset.UtcNow).WithMessage("Since must be in the past.")
            .Must(since => since > DateTimeOffset.UtcNow.AddDays(-365)).WithMessage("Since cannot be older than a year.");
    }
}
