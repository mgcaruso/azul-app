using Azul.Api.DTOs.Suggestions;
using Azul.Api.Services.Suggestions;
using FluentValidation;

namespace Azul.Api.Validators;

public class ServiceSuggestionCreateDtoValidator : AbstractValidator<ServiceSuggestionCreateDto>
{
    public ServiceSuggestionCreateDtoValidator()
    {
        RuleFor(x => x.Text)
            .Must(text => ServiceSuggestionText.IsValidLength(text))
            .WithMessage($"The text must have between {ServiceSuggestionText.MinLength} and {ServiceSuggestionText.MaxLength} characters.");
    }
}
