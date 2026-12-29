namespace EventTicket.Application.Common;

public static class TextSummary
{
    /// <summary>Puts the text on one line and cuts it after a whole word if it is too long.</summary>
    public static string Shorten(string text, int maxLength)
    {
        var line = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (line.Length <= maxLength)
        {
            return line;
        }

        // One character is kept free for the ellipsis.
        var end = line.LastIndexOf(' ', maxLength - 1);
        if (end <= 0)
        {
            // One very long word. An emoji is two chars, which must stay together.
            end = char.IsHighSurrogate(line[maxLength - 2]) ? maxLength - 2 : maxLength - 1;
        }

        return line[..end].TrimEnd(' ', ',', '.', ';', ':') + "…";
    }
}
