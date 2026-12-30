using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using FluentValidation;
using Microsoft.Extensions.Localization;

namespace EventTicket.Application.Validators;

public class TicketTypeFormViewModelValidator : AbstractValidator<TicketTypeFormViewModel>
{
    public TicketTypeFormViewModelValidator(IStringLocalizer<Texts> texts)
    {
        RuleFor(f => f.Price)
            .Must(price => price is null || decimal.Round(price.Value, 2) == price)
            .WithMessage(_ => texts["The price can have at most 2 decimals."]);
    }
}
