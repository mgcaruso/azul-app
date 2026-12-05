using Azul.Api.DTOs.Suggestions;
using FluentValidation;

namespace Azul.Api.Validators;

public class OfferingSuggestionDismissDtoValidator : AbstractValidator<OfferingSuggestionDismissDto>
{
    public OfferingSuggestionDismissDtoValidator()
    {
        RuleFor(x => x.NormalizedText)
            .NotEmpty().WithMessage("The text is required.")
            .MaximumLength(80).WithMessage("The text cannot exceed 80 characters.");
    }
}
