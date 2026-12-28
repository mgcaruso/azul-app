using Azul.Api.DTOs.Users;
using FluentValidation;

namespace Azul.Api.Validators;

public class AdminUserSearchQueryValidator : AbstractValidator<AdminUserSearchQuery>
{
    public AdminUserSearchQueryValidator()
    {
        Include(new PageQueryValidator());

        RuleFor(x => x.Text)
            .MaximumLength(100).WithMessage("Text cannot be longer than 100 characters.");
    }
}
