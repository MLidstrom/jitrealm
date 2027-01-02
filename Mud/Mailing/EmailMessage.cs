namespace JitRealm.Mud.Mailing;

/// <param name="Kind">What it is about, for the log; the address and the text are never logged.</param>
public sealed record EmailMessage(string Kind, string To, string Subject, string Text, string Html);

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
