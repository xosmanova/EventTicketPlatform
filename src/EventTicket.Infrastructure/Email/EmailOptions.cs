using MimeKit;

namespace EventTicket.Infrastructure.Email;

public class EmailOptions
{
    public const string SectionName = "Email";

    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;

    /// <summary>Leave empty for a server without a login.</summary>
    public string? User { get; set; }

    /// <summary>Secret. Comes from user-secrets or environment variables, never from appsettings files.</summary>
    public string? Password { get; set; }

    public string FromAddress { get; set; } = string.Empty;

    /// <summary>Requires an encrypted connection. Port 465 is encrypted from the start, other ports use STARTTLS.</summary>
    public bool UseSsl { get; set; } = true;

    public bool IsValid =>
        !string.IsNullOrWhiteSpace(Host)
        && Port is > 0 and <= 65535
        && MailboxAddress.TryParse(FromAddress, out _);
}
