using EventTicket.Application.Validators;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace EventTicket.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services) =>
        services.AddValidatorsFromAssemblyContaining<RegisterViewModelValidator>();
}
