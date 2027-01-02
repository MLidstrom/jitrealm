using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using JitRealm.Mud.Configuration;

namespace JitRealm.Mud.Mailing;

/// <summary>Sends through a mail service. The connection is encrypted before the password is given.</summary>
public sealed class SmtpEmailSender(EmailSettings settings) : IEmailSender
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        using var mail = Compose(settings, message);
        using var client = new SmtpClient(settings.Host, settings.Port)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(settings.UserName, settings.Password)
        };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        await client.SendMailAsync(mail, timeout.Token);
    }

    internal static MailMessage Compose(EmailSettings settings, EmailMessage message)
    {
        var mail = new MailMessage
        {
            From = new MailAddress(settings.From, settings.FromName, Encoding.UTF8),
            Subject = message.Subject,
            SubjectEncoding = Encoding.UTF8,
            Body = message.Text,
            BodyEncoding = Encoding.UTF8
        };
        mail.To.Add(new MailAddress(message.To));
        mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.Html, Encoding.UTF8, MediaTypeNames.Text.Html));
        // SmtpClient leaves this out, and mail without it looks like spam
        mail.Headers.Add("Message-ID", $"<{Guid.NewGuid():N}@{mail.From.Host}>");
        // No out-of-office replies, please
        mail.Headers.Add("Auto-Submitted", "auto-generated");
        return mail;
    }
}
