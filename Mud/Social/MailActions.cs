namespace JitRealm.Mud.Social;

/// <summary>
/// The mail commands as a post office offers them (<see cref="IPostOffice"/>): list, send, read and delete letters.
/// Output goes through a callback, so the same code serves any way of running a local command.
/// </summary>
public static class MailActions
{
    public static readonly LocalCommandInfo Command = new(
        "mail",
        new[] { "letters" },
        "mail | mail send <player> <text> | mail read <number> | mail delete <number>",
        "Send letters to players and read the ones sent to you");

    public static async Task RunAsync(WorldState state, string playerId, string[] args, Action<string> output)
    {
        if (state.Mail is not { } mail)
        {
            output("Mail is not available.");
            return;
        }

        var session = state.Sessions.GetByPlayerId(playerId);
        var me = session?.PlayerName;
        if (me is null) return;

        var verb = args.Length == 0 ? "list" : args[0].ToLowerInvariant();
        switch (verb)
        {
            case "list":
                await ListAsync(output, mail, me);
                break;
            case "read":
            case "delete":
                await ReadOrDeleteAsync(output, mail, me, verb, args);
                break;
            case "send":
                await SendAsync(state, playerId, output, mail, me, session!.IsWizard, args.Skip(1).ToArray());
                break;
            default:
                // mail <player> <text>
                await SendAsync(state, playerId, output, mail, me, session!.IsWizard, args);
                break;
        }
    }

    private static async Task ListAsync(Action<string> output, MailService mail, string me)
    {
        var inbox = await mail.InboxAsync(me);
        if (inbox.Count == 0)
        {
            output("Your mailbox is empty. Send a letter with: mail send <player> <text>");
            return;
        }

        output("=== Mail ===");
        for (var i = 0; i < inbox.Count; i++)
        {
            var m = inbox[i];
            var preview = m.Text.Length <= 40 ? m.Text : m.Text[..40] + "...";
            output($"  {i + 1,2}. {(m.Read ? "    " : "[new]")} {m.From}, {m.SentAt:yyyy-MM-dd HH:mm}: {preview}");
        }
        output("Read one with: mail read <number>");
    }

    private static async Task ReadOrDeleteAsync(Action<string> output, MailService mail, string me, string verb, string[] args)
    {
        if (args.Length < 2 || !int.TryParse(args[1], out var number))
        {
            output($"Usage: mail {verb} <number>");
            return;
        }

        if (verb == "delete")
        {
            output(await mail.DeleteAsync(me, number) ? "The letter is thrown away." : "There is no such letter.");
            return;
        }

        var letter = await mail.ReadAsync(me, number);
        if (letter is null)
        {
            output("There is no such letter.");
            return;
        }

        output($"From {letter.From}, {letter.SentAt:yyyy-MM-dd HH:mm}:");
        output(letter.Text);
    }

    private static async Task SendAsync(WorldState state, string playerId, Action<string> output, MailService mail,
        string me, bool isWizard, string[] args)
    {
        if (args.Length < 2)
        {
            output("Usage: mail send <player> <text>");
            return;
        }

        var to = await mail.FindPlayerAsync(args[0]);
        if (to is null)
        {
            output($"There is no player named '{args[0]}'.");
            return;
        }

        var result = await mail.SendAsync(me, to, string.Join(' ', args.Skip(1)), isWizard);
        switch (result)
        {
            case MailSendResult.Sent:
                output($"Your letter to {to} is sent.");
                NotifyIfOnline(state, playerId, me, to);
                break;
            case MailSendResult.MailboxFull:
                output($"{to}'s mailbox is full.");
                break;
            case MailSendResult.TooSoon:
                output($"You have just sent a letter. Wait {MailService.MinSecondsBetween} seconds before the next.");
                break;
            default:
                output("Usage: mail send <player> <text>");
                break;
        }
    }

    private static void NotifyIfOnline(WorldState state, string senderId, string senderName, string to)
    {
        var session = state.Sessions.GetByPlayerName(to);
        if (session?.PlayerId is not { } recipientId || !session.IsConnected) return;
        if (IgnoreList.Blocks(state, recipientId, senderId)) return;

        state.Messages.Enqueue(new MudMessage(senderId, recipientId, MessageType.Notice,
            $"A letter from {senderName} is waiting for you at the post office.", null));
    }
}
