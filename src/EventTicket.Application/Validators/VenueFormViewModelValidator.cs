using EventTicket.Application.ViewModels;
using FluentValidation;

namespace EventTicket.Application.Validators;

public class VenueFormViewModelValidator : AbstractValidator<VenueFormViewModel>
{
    public VenueFormViewModelValidator()
    {
        const string message = "Enter both the latitude and the longitude, or leave both empty.";

        RuleFor(f => f.Latitude).NotNull().When(f => f.Longitude.HasValue).WithMessage(message);
        RuleFor(f => f.Longitude).NotNull().When(f => f.Latitude.HasValue).WithMessage(message);
    }
}
