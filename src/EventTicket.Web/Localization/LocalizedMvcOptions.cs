using System.ComponentModel.DataAnnotations;
using System.Globalization;
using EventTicket.Application.Resources;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;

namespace EventTicket.Web.Localization;

/// <summary>Translates the messages that MVC and the validation attributes have built in.</summary>
public class LocalizedMvcOptions(IStringLocalizer<Texts> texts) : IConfigureOptions<MvcOptions>
{
    public void Configure(MvcOptions options)
    {
        var messages = options.ModelBindingMessageProvider;
        messages.SetAttemptedValueIsInvalidAccessor((value, field) => texts["The value '{0}' is not valid for {1}.", value, field]);
        messages.SetNonPropertyAttemptedValueIsInvalidAccessor(value => texts["The value '{0}' is not valid.", value]);
        messages.SetValueIsInvalidAccessor(value => texts["The value '{0}' is not valid.", value]);
        messages.SetUnknownValueIsInvalidAccessor(field => texts["The supplied value is invalid for {0}.", field]);
        messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => texts["The supplied value is invalid."]);
        messages.SetValueMustBeANumberAccessor(field => texts["The field {0} must be a number.", field]);
        messages.SetNonPropertyValueMustBeANumberAccessor(() => texts["The field must be a number."]);
        messages.SetValueMustNotBeNullAccessor(field => texts["The {0} field is required.", field]);
        messages.SetMissingBindRequiredValueAccessor(field => texts["The {0} field is required.", field]);
        messages.SetMissingKeyOrValueAccessor(() => texts["A value is required."]);
        messages.SetMissingRequestBodyRequiredValueAccessor(() => texts["A non-empty request body is required."]);

        options.ModelMetadataDetailsProviders.Add(new DefaultMessages());

        // Browsers always send the numbers of <input type="number"> as "12.50". In the Azerbaijani format
        // the point separates thousands, so MVC would read that as 1250.
        options.ValueProviderFactories.RemoveType<FormValueProviderFactory>();
        options.ValueProviderFactories.RemoveType<JQueryFormValueProviderFactory>();
        options.ValueProviderFactories.Insert(0, new InvariantFormValueProviderFactory());
    }

    /// <summary>
    /// Attributes only translate a message that is set on them. This sets the standard message, which is then
    /// the key of the translation.
    /// </summary>
    private class DefaultMessages : IValidationMetadataProvider
    {
        public void CreateValidationMetadata(ValidationMetadataProviderContext context)
        {
            foreach (var attribute in context.ValidationMetadata.ValidatorMetadata.OfType<ValidationAttribute>())
            {
                if (attribute.ErrorMessage is null && attribute.ErrorMessageResourceName is null)
                {
                    attribute.ErrorMessage = ValidationMessages.GetKey(attribute);
                }
            }
        }
    }

    private class InvariantFormValueProviderFactory : IValueProviderFactory
    {
        public async Task CreateValueProviderAsync(ValueProviderFactoryContext context)
        {
            var request = context.ActionContext.HttpContext.Request;
            if (!request.HasFormContentType)
            {
                return;
            }

            IFormCollection form;
            try
            {
                form = await request.ReadFormAsync();
            }
            catch (Exception exception) when (exception is InvalidDataException or IOException)
            {
                // Gives a 400 answer, like the factory that this one replaces.
                throw new ValueProviderException(exception.Message, exception);
            }

            context.ValueProviders.Add(new FormValueProvider(BindingSource.Form, form, CultureInfo.InvariantCulture));
        }
    }
}
