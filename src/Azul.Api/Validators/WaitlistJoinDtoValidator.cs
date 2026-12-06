using Azul.Api.DTOs.Waitlist;
using FluentValidation;

namespace Azul.Api.Validators;

public class WaitlistJoinDtoValidator : AbstractValidator<WaitlistJoinDto>
{
    public WaitlistJoinDtoValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("The email is required.")
            .MaximumLength(254).WithMessage("The email cannot exceed 254 characters.")
            .EmailAddress().WithMessage("The email is not valid.");
    }
}
