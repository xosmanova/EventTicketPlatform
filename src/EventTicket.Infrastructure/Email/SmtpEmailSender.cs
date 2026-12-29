using EventTicket.Application.Emails;
using EventTicket.Application.Interfaces;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using MimeKit.Utils;

namespace EventTicket.Infrastructure.Email;

public class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    private const int ImplicitSslPort = 465;

    public async Task SendAsync(EmailMessage email, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        using var message = CreateMessage(email, settings.FromAddress);

        using var client = new SmtpClient { Timeout = 30_000 };
        await client.ConnectAsync(settings.Host, settings.Port, GetSecurity(settings), cancellationToken);
        if (!string.IsNullOrEmpty(settings.User))
        {
            await client.AuthenticateAsync(settings.User, settings.Password ?? string.Empty, cancellationToken);
        }

        await client.SendAsync(new SendRequest(message), cancellationToken);

        try
        {
            await client.DisconnectAsync(quit: true, cancellationToken);
        }
        catch (Exception)
        {
            // The server has already accepted the email. An error here would make the queue send it again.
        }
    }

    private static SecureSocketOptions GetSecurity(EmailOptions settings) => settings switch
    {
        { UseSsl: false } => SecureSocketOptions.None,
        { Port: ImplicitSslPort } => SecureSocketOptions.SslOnConnect,
        _ => SecureSocketOptions.StartTls
    };

    private static MimeMessage CreateMessage(EmailMessage email, string fromAddress)
    {
        var body = new BodyBuilder { TextBody = email.Text, HtmlBody = email.Html };
        foreach (var attachment in email.Attachments)
        {
            body.Attachments.Add(attachment.FileName, attachment.Content, ContentType.Parse(attachment.ContentType));
        }

        var message = new MimeMessage { Subject = email.Subject, Body = body.ToMessageBody() };
        var from = new MailboxAddress(EmailLayout.SiteName, fromAddress);
        message.From.Add(from);
        message.To.Add(new MailboxAddress(null, email.To));

        // By default the id contains the name of this computer.
        message.MessageId = MimeUtils.GenerateMessageId(from.Domain);
        return message;
    }
}
