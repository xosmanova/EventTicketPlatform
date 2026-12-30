namespace EventTicket.Domain.Constants;

/// <summary>The languages of the website, emails and API messages.</summary>
public static class Languages
{
    public const string Azerbaijani = "az";
    public const string English = "en";
    public const string Russian = "ru";

    public const string Default = Azerbaijani;

    public static readonly IReadOnlyList<string> All = [Azerbaijani, English, Russian];
}
