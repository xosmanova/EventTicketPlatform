using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using FluentValidation;
using Microsoft.Extensions.Localization;

namespace EventTicket.Application.Validators;

public class VenueFormViewModelValidator : AbstractValidator<VenueFormViewModel>
{
    public VenueFormViewModelValidator(IStringLocalizer<Texts> texts)
    {
        RuleFor(f => f.Latitude).NotNull().When(f => f.Longitude.HasValue)
            .WithMessage(_ => texts["Enter both the latitude and the longitude, or leave both empty."]);
        RuleFor(f => f.Longitude).NotNull().When(f => f.Latitude.HasValue)
            .WithMessage(_ => texts["Enter both the latitude and the longitude, or leave both empty."]);
    }
}
