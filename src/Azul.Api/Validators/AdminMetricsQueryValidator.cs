using Azul.Api.DTOs.Metrics;
using FluentValidation;

namespace Azul.Api.Validators;

public class AdminMetricsQueryValidator : AbstractValidator<AdminMetricsQuery>
{
    public AdminMetricsQueryValidator()
    {
        RuleFor(x => x.Days)
            .InclusiveBetween(1, 365).WithMessage("Days must be between 1 and 365.")
            .When(x => x.Days is not null);
    }
}
