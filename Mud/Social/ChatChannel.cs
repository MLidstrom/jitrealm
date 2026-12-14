namespace JitRealm.Mud.Social;

/// <summary>
/// The open chat channel: one line to every player who has it on. Each player's choice is kept in their state.
/// </summary>
public static class ChatChannel
{
    public const string Key = "chat_off";
    public const int MaxLength = 300;

    public static bool IsOn(IStateStore state) => !state.Get<bool>(Key);

    public static void Run(WorldState state, string playerId, string[] args, Action<string> output)
    {
        var mine = state.CreateContext(playerId).State;
        var first = args.Length == 0 ? "" : args[0].ToLowerInvariant();

        if (args.Length == 0 || first is "on" or "off")
        {
            if (first == "on") mine.Set(Key, false);
            else if (first == "off") mine.Set(Key, true);
            output(IsOn(mine) ? "The chat channel is on. Type: chat <message>" : "The chat channel is off. Type 'chat on' to hear it again.");
            return;
        }

        if (!IsOn(mine))
        {
            output("The chat channel is off. Type 'chat on' first.");
            return;
        }

        var text = PlayerProfile.Clean(string.Join(' ', args), MaxLength);
        if (text is null)
        {
            output("Usage: chat <message>");
            return;
        }

        var name = state.Sessions.GetByPlayerId(playerId)?.PlayerName ?? "Someone";
        var line = $"[Chat] {name}: {text}";
        output(line);

        foreach (var session in state.Sessions.GetAll())
        {
            if (!session.IsConnected || session.PlayerId is not { } id || id == playerId) continue;
            if (!IsOn(state.CreateContext(id).State) || IgnoreList.Blocks(state, id, playerId)) continue;

            state.Messages.Enqueue(new MudMessage(playerId, id, MessageType.Notice, line, null));
        }
    }
}
