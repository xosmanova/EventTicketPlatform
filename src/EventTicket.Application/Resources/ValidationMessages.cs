using System.ComponentModel.DataAnnotations;

namespace EventTicket.Application.Resources;

public static class ValidationMessages
{
    /// <summary>The key of the standard message of a validation attribute. Null for attributes without one here.</summary>
    public static string? GetKey(ValidationAttribute attribute) => attribute switch
    {
        RequiredAttribute => "The {0} field is required.",
        StringLengthAttribute { MinimumLength: > 0 } =>
            "The field {0} must be a string with a minimum length of {2} and a maximum length of {1}.",
        StringLengthAttribute => "The field {0} must be a string with a maximum length of {1}.",
        RangeAttribute => "The field {0} must be between {1} and {2}.",
        EmailAddressAttribute => "The {0} field is not a valid e-mail address.",
        _ => null
    };
}
