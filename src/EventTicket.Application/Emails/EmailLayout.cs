using System.Net;
using System.Text;
using EventTicket.Application.Common;

namespace EventTicket.Application.Emails;

/// <summary>One part of an email. Texts are plain text; the layout encodes them.</summary>
public abstract record EmailBlock
{
    public record Paragraph(string Text) : EmailBlock;

    /// <summary>Text that somebody else wrote, such as a rejection reason.</summary>
    public record Quote(string Text) : EmailBlock;

    /// <summary>Labels with their values. The last row is emphasized when it is a total.</summary>
    public record Details(IReadOnlyList<(string Label, string Value)> Rows, bool HasTotal = false) : EmailBlock;

    /// <param name="LinkLabel">Stands before the address, which is also shown as text.</param>
    public record Button(string Text, string Url, string LinkLabel) : EmailBlock;
}

/// <summary>
/// Turns the blocks of an email into HTML and plain text, so both versions always say the same.
/// Mail programs ignore style sheets in different ways, so the HTML uses tables and inline styles.
/// </summary>
public static class EmailLayout
{
    public const string SiteName = "EventTicket";

    private const string Font = "font-family:'Segoe UI',Helvetica,Arial,sans-serif;";

    public static EmailMessage Create(
        string to, string subject, string homeUrl, string footer, IReadOnlyList<EmailBlock> blocks)
    {
        // A line break in an event title must not end up in the subject header.
        subject = string.Concat(subject.Select(c => char.IsControl(c) ? ' ' : c));
        return new EmailMessage(to, subject, ToHtml(subject, homeUrl, footer, blocks), ToText(subject, homeUrl, footer, blocks));
    }

    private static string ToHtml(string title, string homeUrl, string footer, IReadOnlyList<EmailBlock> blocks) =>
        $$"""
        <!DOCTYPE html>
        <html lang="{{CurrentLanguage.Code}}">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>{{Encode(title)}}</title>
        <style>
        @media (max-width: 480px) {
          .outer { padding: 12px 8px !important; }
          .content { padding: 24px 20px !important; }
          .button { display: block !important; }
        }
        </style>
        </head>
        <body style="margin:0;padding:0;background-color:#f3f4f8;">
        <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background-color:#f3f4f8;">
        <tr><td class="outer" align="center" style="padding:32px 16px;">
        <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:600px;background-color:#ffffff;border-radius:12px;overflow:hidden;">
        <tr><td style="padding:20px 32px;background-color:#4338ca;">
        <a href="{{Encode(homeUrl)}}" style="{{Font}}font-size:20px;font-weight:700;color:#ffffff;text-decoration:none;">{{SiteName}}</a>
        </td></tr>
        <tr><td class="content" style="{{Font}}padding:32px;font-size:16px;line-height:1.5;color:#212529;overflow-wrap:anywhere;">
        <h1 style="margin:0 0 16px;font-size:22px;line-height:1.3;color:#212529;">{{Encode(title)}}</h1>
        {{string.Concat(blocks.Select(ToHtml))}}</td></tr>
        <tr><td style="{{Font}}padding:20px 32px;border-top:1px solid #e5e7eb;font-size:13px;line-height:1.5;color:#5c636a;">
        {{Encode(footer)}}<br><a href="{{Encode(homeUrl)}}" style="color:#5c636a;">{{Encode(homeUrl)}}</a>
        </td></tr>
        </table>
        </td></tr>
        </table>
        </body>
        </html>
        """;

    private static string ToHtml(EmailBlock block) => block switch
    {
        EmailBlock.Paragraph p => $"<p style=\"margin:0 0 16px;\">{EncodeLines(p.Text)}</p>\n",
        EmailBlock.Quote q =>
            $"<blockquote style=\"margin:0 0 16px;padding:12px 16px;border-left:4px solid #4338ca;background-color:#f3f4f8;\">{EncodeLines(q.Text)}</blockquote>\n",
        EmailBlock.Details d => ToHtml(d),
        // The address is also shown as text in case the button does not work.
        EmailBlock.Button b =>
            $"""
            <p style="margin:24px 0 16px;"><a class="button" href="{Encode(b.Url)}" style="display:inline-block;padding:12px 24px;border-radius:8px;background-color:#4338ca;color:#ffffff;font-weight:600;text-align:center;text-decoration:none;">{Encode(b.Text)}</a></p>
            <p style="margin:0 0 16px;font-size:13px;color:#5c636a;">{Encode(b.LinkLabel)} <a href="{Encode(b.Url)}" style="color:#4338ca;word-break:break-all;">{Encode(b.Url)}</a></p>

            """,
        _ => throw new ArgumentOutOfRangeException(nameof(block))
    };

    private static string ToHtml(EmailBlock.Details details)
    {
        var html = new StringBuilder(
            "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 16px;border-top:1px solid #e5e7eb;\">\n");
        for (var i = 0; i < details.Rows.Count; i++)
        {
            var (label, value) = details.Rows[i];
            var weight = details.HasTotal && i == details.Rows.Count - 1 ? "700" : "400";
            const string cell = "padding:8px 0;border-bottom:1px solid #e5e7eb;vertical-align:top;font-size:15px;";
            html.Append(
                $"<tr><td style=\"{Font}{cell}padding-right:16px;color:#5c636a;font-weight:{weight};\">{Encode(label)}</td>" +
                $"<td align=\"right\" style=\"{Font}{cell}color:#212529;font-weight:{weight};\">{Encode(value)}</td></tr>\n");
        }

        return html.Append("</table>\n").ToString();
    }

    private static string ToText(string title, string homeUrl, string footer, IReadOnlyList<EmailBlock> blocks)
    {
        var text = new StringBuilder($"{SiteName}\n\n{title}\n\n");
        foreach (var block in blocks)
        {
            text.Append(block switch
            {
                EmailBlock.Paragraph p => p.Text,
                EmailBlock.Quote q => "> " + NormalizeLines(q.Text).Replace("\n", "\n> "),
                EmailBlock.Details d => string.Join("\n", d.Rows.Select(r => $"{r.Label}: {r.Value}")),
                EmailBlock.Button b => $"{b.Text}:\n{b.Url}",
                _ => throw new ArgumentOutOfRangeException(nameof(blocks))
            });
            text.Append("\n\n");
        }

        return text.Append($"--\n{footer}\n{homeUrl}\n").ToString();
    }

    private static string Encode(string text) => WebUtility.HtmlEncode(text);

    private static string EncodeLines(string text) => Encode(NormalizeLines(text)).Replace("\n", "<br>");

    private static string NormalizeLines(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');
}
