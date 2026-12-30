using Microsoft.Extensions.Localization;

namespace EventTicket.Application.Resources;

/// <summary>
/// The name of the resource files Texts.az.resx, Texts.en.resx and Texts.ru.resx, which have all texts of the
/// application. The key of a text is the English text. Keys must differ in more than upper and lower case.
/// </summary>
public sealed class Texts;

public static class TextsExtensions
{
    /// <summary>The name of an enum value or role as users see it. The keys look like "EventStatus.Pending".</summary>
    public static string Name<TEnum>(this IStringLocalizer texts, TEnum value) where TEnum : struct, Enum =>
        texts[$"{typeof(TEnum).Name}.{value}"];

    public static string RoleName(this IStringLocalizer texts, string? role) =>
        string.IsNullOrEmpty(role) ? string.Empty : texts[$"Role.{role}"];
}
