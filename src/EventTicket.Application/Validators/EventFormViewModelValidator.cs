using EventTicket.Application.ViewModels;
using FluentValidation;

namespace EventTicket.Application.Validators;

/// <summary>The service checks the rules that need the clock or the database.</summary>
public class EventFormViewModelValidator : AbstractValidator<EventFormViewModel>
{
    public EventFormViewModelValidator()
    {
        RuleFor(f => f.EndDate)
            .GreaterThan(f => f.StartDate)
            .When(f => f.StartDate.HasValue)
            .WithMessage("The event must end after it starts.");
    }
}
