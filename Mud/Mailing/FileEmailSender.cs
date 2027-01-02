using JitRealm.Mud.Persistence;

namespace JitRealm.Mud.Mailing;

/// <summary>Writes the mail to a folder instead of sending it, for tests and for trying the game at home.</summary>
public sealed class FileEmailSender(string directory) : IEmailSender
{
    private int _count;

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        // Sorted by name they are in the order they were sent
        var name = $"{DateTime.Now:yyyyMMdd-HHmmssfff}-{Interlocked.Increment(ref _count):D4}-{message.Kind}.txt";
        return AtomicFile.WriteTextAsync(Path.Combine(directory, name), $"To: {message.To}\nSubject: {message.Subject}\n\n{message.Text}");
    }
}
