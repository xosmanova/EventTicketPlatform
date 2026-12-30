using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using FluentValidation;
using Microsoft.Extensions.Localization;

namespace EventTicket.Application.Validators;

/// <summary>The service checks the rules that need the clock or the database.</summary>
public class EventFormViewModelValidator : AbstractValidator<EventFormViewModel>
{
    public EventFormViewModelValidator(IStringLocalizer<Texts> texts)
    {
        RuleFor(f => f.EndDate)
            .GreaterThan(f => f.StartDate)
            .When(f => f.StartDate.HasValue)
            .WithMessage(_ => texts["The event must end after it starts."]);
    }
}
