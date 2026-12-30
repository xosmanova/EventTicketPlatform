using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using FluentValidation;
using Microsoft.Extensions.Localization;

namespace EventTicket.Application.Validators;

// The validators in this folder add the rules that validation attributes cannot express. The attributes stay
// on the models because the browser validation and the OpenAPI document are generated from them.

public class RegisterViewModelValidator : AbstractValidator<RegisterViewModel>
{
    public RegisterViewModelValidator(IStringLocalizer<Texts> texts)
    {
        // [EmailAddress] also accepts addresses without a real domain, such as "name@host".
        RuleFor(m => m.Email)
            .Matches(@"^\s*[^@\s]+@[^@\s.]+(\.[^@\s.]+)+\s*$")
            .WithMessage(_ => texts["Enter a complete email address, such as name@example.com."]);
    }
}
