namespace EventTicket.Application.Emails;

/// <param name="Html">The version most mail programs show.</param>
/// <param name="Text">The same content for mail programs that do not show HTML.</param>
public record EmailMessage(string To, string Subject, string Html, string Text)
{
    public IReadOnlyList<EmailAttachment> Attachments { get; init; } = [];
}

public record EmailAttachment(string FileName, string ContentType, byte[] Content);
