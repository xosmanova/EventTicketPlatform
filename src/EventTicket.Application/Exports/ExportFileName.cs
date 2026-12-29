using System.Globalization;
using System.Text;

namespace EventTicket.Application.Exports;

public static class ExportFileName
{
    private const int MaxNameLength = 80;

    /// <summary>Returns for example "attendees-Yeni-Il-Konserti-2026-12-29.xlsx".</summary>
    public static string Create(string name, DateOnly date, ExportFormat format) =>
        $"{Clean(name)}-{date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.{(format == ExportFormat.Csv ? "csv" : "xlsx")}";

    /// <summary>Keeps only the letters A to Z, digits, hyphens and underscores. Accents are removed, the rest becomes a hyphen.</summary>
    private static string Clean(string name)
    {
        var result = new StringBuilder();

        // Splits letters such as ö and ş into the letter and its accent. These Azerbaijani letters have no such form.
        foreach (var c in name.Replace('ə', 'e').Replace('Ə', 'E').Replace('ı', 'i').Normalize(NormalizationForm.FormD))
        {
            if (char.IsAsciiLetterOrDigit(c) || c == '_')
            {
                result.Append(c);
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark
                && result.Length > 0 && result[^1] != '-')
            {
                result.Append('-');
            }
        }

        var cleaned = result.ToString();
        return cleaned[..Math.Min(cleaned.Length, MaxNameLength)].Trim('-');
    }
}
