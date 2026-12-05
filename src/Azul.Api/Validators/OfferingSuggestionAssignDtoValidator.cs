using Azul.Api.DTOs.Suggestions;
using FluentValidation;

namespace Azul.Api.Validators;

public class OfferingSuggestionAssignDtoValidator : AbstractValidator<OfferingSuggestionAssignDto>
{
    public OfferingSuggestionAssignDtoValidator()
    {
        RuleFor(x => x.NormalizedText)
            .NotEmpty().WithMessage("The text is required.")
            .MaximumLength(80).WithMessage("The text cannot exceed 80 characters.");

        RuleFor(x => x.OfferingId)
            .NotNull().WithMessage("The service is required.");
    }
}
