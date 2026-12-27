using EventTicket.Application.ViewModels;
using FluentValidation;

namespace EventTicket.Application.Validators;

public class TicketTypeFormViewModelValidator : AbstractValidator<TicketTypeFormViewModel>
{
    public TicketTypeFormViewModelValidator()
    {
        RuleFor(f => f.Price)
            .Must(price => price is null || decimal.Round(price.Value, 2) == price)
            .WithMessage("The price can have at most 2 decimals.");
    }
}
