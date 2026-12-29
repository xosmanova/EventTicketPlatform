using EventTicket.Application.ViewModels;
using EventTicket.Domain.Enums;
using FluentValidation;

namespace EventTicket.Application.Validators;

/// <summary>The service checks the rules that need the database.</summary>
public class DiscountCodeFormViewModelValidator : AbstractValidator<DiscountCodeFormViewModel>
{
    public DiscountCodeFormViewModelValidator()
    {
        // Only these characters, so upper and lower case mean the same in every language.
        RuleFor(f => f.Code)
            .Matches(@"^\s*[A-Za-z0-9_-]+\s*$")
            .WithMessage("Use only the letters A to Z, digits, - and _.");

        RuleFor(f => f.Type).IsInEnum();

        RuleFor(f => f.Value)
            .Must(value => value is null || decimal.Round(value.Value, 2) == value)
            .WithMessage("The value can have at most 2 decimals.");

        RuleFor(f => f.Value)
            .LessThanOrEqualTo(100)
            .When(f => f.Type == DiscountType.Percentage)
            .WithMessage("A percentage cannot be higher than 100.");

        RuleFor(f => f.ValidUntil)
            .GreaterThan(f => f.ValidFrom)
            .When(f => f.ValidFrom.HasValue)
            .WithMessage("The code must end after it starts.");
    }
}
