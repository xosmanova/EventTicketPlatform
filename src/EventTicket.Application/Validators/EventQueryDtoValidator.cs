using EventTicket.Application.Dtos;
using FluentValidation;

namespace EventTicket.Application.Validators;

public class EventQueryDtoValidator : AbstractValidator<EventQueryDto>
{
    public EventQueryDtoValidator()
    {
        // The lengths of the database columns.
        RuleFor(q => q.Search).MaximumLength(200);
        RuleFor(q => q.City).MaximumLength(100);
        RuleFor(q => q.CategoryId).GreaterThan(0);
    }
}
