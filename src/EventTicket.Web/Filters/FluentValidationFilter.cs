using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Options;

namespace EventTicket.Web.Filters;

/// <summary>
/// Runs the FluentValidation validator of every action argument that has one and adds the errors to ModelState.
/// Pages then show them like any other error, and API controllers answer with a 400 ProblemDetails.
/// </summary>
public class FluentValidationFilter(IOptions<ApiBehaviorOptions> apiOptions) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var parameter in context.ActionDescriptor.Parameters)
        {
            if (context.ActionArguments.TryGetValue(parameter.Name, out var argument) && argument is not null)
            {
                await ValidateAsync(context, argument, parameter.BindingInfo?.BinderModelName);
            }
        }

        if (!context.ModelState.IsValid && context.Controller is not Controller)
        {
            context.Result = apiOptions.Value.InvalidModelStateResponseFactory(context);
            return;
        }

        await next();
    }

    private static async Task ValidateAsync(ActionExecutingContext context, object argument, string? prefix)
    {
        var services = context.HttpContext.RequestServices;
        if (services.GetService(typeof(IValidator<>).MakeGenericType(argument.GetType())) is not IValidator validator)
        {
            return;
        }

        var result = await validator.ValidateAsync(
            new ValidationContext<object>(argument), context.HttpContext.RequestAborted);

        foreach (var error in result.Errors)
        {
            var key = string.IsNullOrEmpty(prefix) ? error.PropertyName : $"{prefix}.{error.PropertyName}";

            // One message per field is enough: skip fields that already failed an attribute.
            if (context.ModelState.GetFieldValidationState(key) != ModelValidationState.Invalid)
            {
                context.ModelState.AddModelError(key, error.ErrorMessage);
            }
        }
    }
}
