using EventTicket.Application.Dtos;
using FluentValidation;

namespace EventTicket.Application.Validators;

/// <summary>The same limits as registration, so no longer value can ever be correct.</summary>
public class LoginRequestDtoValidator : AbstractValidator<LoginRequestDto>
{
    public LoginRequestDtoValidator()
    {
        RuleFor(r => r.Email).MaximumLength(256);
        RuleFor(r => r.Password).MaximumLength(100);
    }
}
