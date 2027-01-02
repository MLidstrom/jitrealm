using System.Net.Mail;
using System.Threading.Channels;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Mailing;

/// <summary>
/// Sends mail in the background, one at a time, so that nobody waits for it and the time a request
/// takes does not tell whether a mail was sent. Safe to call from any thread.
/// </summary>
public sealed class EmailOutbox : IAsyncDisposable
{
    private static readonly TimeSpan[] Pauses = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10)];

    private readonly Channel<EmailMessage> _queue = Channel.CreateBounded<EmailMessage>(
        new BoundedChannelOptions(500) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });
    private readonly CancellationTokenSource _stop = new();
    private readonly IEmailSender _sender;
    private readonly Task _worker;

    public EmailOutbox(IEmailSender sender)
    {
        _sender = sender;
        _worker = Task.Run(RunAsync);
    }

    public static EmailOutbox Create(EmailSettings settings) =>
        new(settings.UsesSmtp ? new SmtpEmailSender(settings) : new FileEmailSender(DataPath.Resolve(settings.OutboxDirectory)));

    public void Post(EmailMessage message)
    {
        if (!_queue.Writer.TryWrite(message))
            Log.For("Email").LogError("The {Kind} mail was not sent: too many are waiting", message.Kind);
    }

    private async Task RunAsync()
    {
        try
        {
            await foreach (var message in _queue.Reader.ReadAllAsync(_stop.Token))
                await SendAsync(message);
        }
        catch (OperationCanceledException)
        {
            // The server is stopping
        }
    }

    private async Task SendAsync(EmailMessage message)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await _sender.SendAsync(message, _stop.Token);
                Log.For("Email").LogInformation("Sent a {Kind} mail", message.Kind);
                return;
            }
            catch (Exception ex) when (!_stop.IsCancellationRequested)
            {
                // Not the exception itself: a mail server's answer often repeats the address
                var reason = ex is SmtpException smtp ? $"{ex.GetType().Name} {smtp.StatusCode}" : ex.GetType().Name;
                if (attempt >= Pauses.Length)
                {
                    Log.For("Email").LogError("The {Kind} mail was not sent: {Reason}", message.Kind, reason);
                    return;
                }

                Log.For("Email").LogWarning("The {Kind} mail failed and is tried again: {Reason}", message.Kind, reason);
                await Task.Delay(Pauses[attempt], _stop.Token);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        _queue.Writer.TryComplete();
        await Task.WhenAny(_worker, Task.Delay(TimeSpan.FromSeconds(5)));
        await _stop.CancelAsync();
    }
}
