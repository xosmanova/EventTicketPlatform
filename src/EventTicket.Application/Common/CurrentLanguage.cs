using System.Globalization;
using EventTicket.Domain.Constants;

namespace EventTicket.Application.Common;

public static class CurrentLanguage
{
    /// <summary>The language of the current request.</summary>
    public static string Code =>
        Languages.All.FirstOrDefault(l => l == CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) ?? Languages.Default;

    /// <summary>
    /// Texts, dates and numbers are in this language until the result is disposed. Used for emails and PDF files,
    /// because the person who gets them is often not the one who made the request.
    /// </summary>
    public static IDisposable Use(string language)
    {
        var scope = new Scope(CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        var culture = CultureInfo.GetCultureInfo(Languages.All.Contains(language) ? language : Languages.Default);
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        return scope;
    }

    private sealed class Scope(CultureInfo culture, CultureInfo uiCulture) : IDisposable
    {
        public void Dispose()
        {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }
}
