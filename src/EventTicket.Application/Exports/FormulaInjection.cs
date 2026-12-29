namespace EventTicket.Application.Exports;

/// <summary>Spreadsheet programs run text such as "=1+1" as a formula. Names and titles come from users, so they must not.</summary>
public static class FormulaInjection
{
    /// <summary>
    /// True for text that starts with =, +, - or @. Spaces and control characters before them are skipped, because
    /// some programs do so too. The full-width forms of these characters also count.
    /// </summary>
    public static bool IsRisky(string text)
    {
        foreach (var c in text)
        {
            if (!char.IsWhiteSpace(c) && !char.IsControl(c))
            {
                return c is '=' or '+' or '-' or '@' or '＝' or '＋' or '－' or '＠';
            }
        }

        return false;
    }

    /// <summary>Puts an apostrophe before risky text, so it is read as text.</summary>
    public static string Escape(string text) => IsRisky(text) ? "'" + text : text;
}
