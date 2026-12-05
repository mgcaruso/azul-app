using Azul.Api.DTOs.Suggestions;
using FluentValidation;

namespace Azul.Api.Validators;

public class ServiceSuggestionDismissDtoValidator : AbstractValidator<ServiceSuggestionDismissDto>
{
    public ServiceSuggestionDismissDtoValidator()
    {
        RuleFor(x => x.NormalizedText)
            .NotEmpty().WithMessage("The text is required.")
            .MaximumLength(80).WithMessage("The text cannot exceed 80 characters.");
    }
}
