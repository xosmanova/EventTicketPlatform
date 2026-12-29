namespace EventTicket.Application.Common;

/// <summary>Links that open a social network with a prepared message.</summary>
public static class ShareLinks
{
    public static string WhatsApp(string title, string url) =>
        $"https://wa.me/?text={Uri.EscapeDataString($"{title} {url}")}";

    public static string Telegram(string title, string url) =>
        $"https://t.me/share/url?url={Uri.EscapeDataString(url)}&text={Uri.EscapeDataString(title)}";

    /// <summary>Facebook takes the title from the meta tags of the page.</summary>
    public static string Facebook(string url) =>
        $"https://www.facebook.com/sharer/sharer.php?u={Uri.EscapeDataString(url)}";

    public static string X(string title, string url) =>
        $"https://x.com/intent/post?url={Uri.EscapeDataString(url)}&text={Uri.EscapeDataString(title)}";
}
