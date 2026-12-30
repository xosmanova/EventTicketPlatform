using System.Globalization;

namespace EventTicket.Application.Common;

public static class Formatting
{
    /// <summary>Returns for example "1,234.50 AZN", or "1.234,50 AZN" when the current language is Azerbaijani.</summary>
    public static string ToAzn(this decimal amount) => $"{amount.ToString("N2", CultureInfo.CurrentCulture)} AZN";
}
