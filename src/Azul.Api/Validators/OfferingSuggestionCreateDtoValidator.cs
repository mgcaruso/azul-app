using Azul.Api.DTOs.Suggestions;
using Azul.Api.Services.Suggestions;
using FluentValidation;

namespace Azul.Api.Validators;

public class OfferingSuggestionCreateDtoValidator : AbstractValidator<OfferingSuggestionCreateDto>
{
    public OfferingSuggestionCreateDtoValidator()
    {
        RuleFor(x => x.Text)
            .Must(text => OfferingSuggestionText.IsValidLength(text))
            .WithMessage($"The text must have between {OfferingSuggestionText.MinLength} and {OfferingSuggestionText.MaxLength} characters.");
    }
}
