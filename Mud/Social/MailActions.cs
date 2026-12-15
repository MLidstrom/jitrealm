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
        "mail | mail send <player> <text> | mail give [quantity] <item> to <player> [: text] | mail read <number> | mail take <number> | mail delete <number>",
        "Send letters, with an item or coins if you like, and read or collect the ones sent to you");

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
            case "give":
                await GiveAsync(state, playerId, output, mail, me, session!.IsWizard, args.Skip(1).ToArray());
                break;
            case "take":
                await TakeAsync(state, playerId, output, mail, me, args);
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
            output($"  {i + 1,2}. {(m.Read ? "    " : "[new]")}{(m.Attachment is null ? "" : "[parcel]")} {m.From}, {m.SentAt.ToLocalTime():yyyy-MM-dd HH:mm}: {preview}");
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
            if (await mail.HasAttachmentAsync(me, number))
            {
                output($"There is still something attached. Collect it first: mail take {number}");
                return;
            }

            output(await mail.DeleteAsync(me, number) ? "The letter is thrown away." : "There is no such letter.");
            return;
        }

        var letter = await mail.ReadAsync(me, number);
        if (letter is null)
        {
            output("There is no such letter.");
            return;
        }

        output($"From {letter.From}, {letter.SentAt.ToLocalTime():yyyy-MM-dd HH:mm}:");
        output(letter.Text);
        if (letter.Attachment is not null)
            output($"Attached: {letter.AttachmentText ?? "a parcel"}. Collect it with: mail take {number}");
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

        // A logged-in recipient's ignore list is in their live state; the account file may be older
        if (!isWizard && IgnoredByOnlineRecipient(state, playerId, to))
        {
            output($"Your letter to {to} is sent.");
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

    private static async Task GiveAsync(WorldState state, string playerId, Action<string> output, MailService mail,
        string me, bool isWizard, string[] args)
    {
        const string usage = "Usage: mail give [quantity] <item> to <player> [: text]";
        var to = Array.FindIndex(args, a => a.Equals("to", StringComparison.OrdinalIgnoreCase));
        if (to < 1 || to >= args.Length - 1)
        {
            output(usage);
            return;
        }

        // Everything after the player's name, from a colon on, is the letter
        var rest = string.Join(' ', args.Skip(to + 1));
        var colon = rest.IndexOf(':');
        var recipientName = (colon < 0 ? rest : rest[..colon]).Trim();
        var text = colon < 0 ? "" : rest[(colon + 1)..].Trim();
        if (text.Length == 0) text = "A parcel for you.";

        var recipient = await mail.FindPlayerAsync(recipientName);
        if (recipient is null)
        {
            output($"There is no player named '{recipientName}'.");
            return;
        }

        if (!isWizard && IgnoredByOnlineRecipient(state, playerId, recipient))
        {
            output($"{recipient} cannot receive parcels from you.");
            return;
        }

        var (quantity, itemName) = StackHelper.ParseQuantityAndName(args.Take(to).ToArray());
        var parcel = MailParcels.Detach(state, playerId, quantity, itemName, output);
        if (parcel is null) return;

        var result = MailSendResult.Refused;
        try
        {
            result = await mail.SendAsync(me, recipient, text, isWizard, parcel.Item, parcel.Text);
        }
        finally
        {
            if (result != MailSendResult.Sent) parcel.Rollback();
        }

        switch (result)
        {
            case MailSendResult.Sent:
                await parcel.CommitAsync();
                output($"Your letter to {recipient} is sent, with {parcel.Text}.");
                NotifyIfOnline(state, playerId, me, recipient);
                break;
            case MailSendResult.MailboxFull:
                output($"{recipient}'s mailbox is full. You keep {parcel.Text}.");
                break;
            case MailSendResult.TooSoon:
                output($"You have just sent a letter. Wait {MailService.MinSecondsBetween} seconds before the next. You keep {parcel.Text}.");
                break;
            case MailSendResult.Refused:
                output($"{recipient} cannot receive parcels from you. You keep {parcel.Text}.");
                break;
            default:
                output(usage);
                break;
        }
    }

    private static async Task TakeAsync(WorldState state, string playerId, Action<string> output, MailService mail, string me, string[] args)
    {
        if (args.Length < 2 || !int.TryParse(args[1], out var number))
        {
            output("Usage: mail take <number>");
            return;
        }

        var letter = (await mail.InboxAsync(me)).ElementAtOrDefault(number - 1);
        if (letter is null)
        {
            output("There is no such letter.");
            return;
        }

        var text = letter.AttachmentText ?? "the parcel";
        var item = await mail.TakeAttachmentAsync(me, number);
        if (item is null)
        {
            output("There is nothing attached to that letter.");
            return;
        }

        if (await MailParcels.GiveAsync(state, playerId, item))
        {
            output($"You take {text} from the letter.");
        }
        else
        {
            await mail.ReturnAttachmentAsync(me, number, item);
            output("The postmaster cannot find what was sent just now. It stays with the letter; try again later.");
        }
    }

    private static bool IgnoredByOnlineRecipient(WorldState state, string senderId, string to)
    {
        var session = state.Sessions.GetByPlayerName(to);
        return session?.PlayerId is { } recipientId && session.IsConnected
            && IgnoreList.Blocks(state, recipientId, senderId);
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
