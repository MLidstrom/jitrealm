using System;
using System.Collections.Generic;
using System.Linq;
using JitRealm.Mud;

/// <summary>
/// RUMOUR_D - the village rumour mill.
/// Remembers what players have done. Every time a story is told it grows, so a single dead
/// goblin becomes an army before long. LLM-driven villagers hear the same gossip.
/// </summary>
public sealed class RumourD : DaemonBase, IRumourDaemon
{
    private const int Remembered = 8;

    public override string DaemonId => "RUMOUR_D";
    public override string Name => "Rumour Daemon";
    public override string Description => "Spreads, and improves, stories about players";

    // Each entry is "told|who|kind|subject", newest first
    private string[] Entries => Ctx?.State.Get<string[]>("rumours") ?? Array.Empty<string>();

    public void Record(string who, string kind, string subject)
    {
        if (Ctx is null)
            return;

        // The same deed again only makes the story fresh, not twice as common
        var deed = $"{who}|{kind}|{subject}";
        var others = Entries.Where(e => e[(e.IndexOf('|') + 1)..] != deed);
        Ctx.State.Set("rumours", others.Prepend($"0|{deed}").Take(Remembered).ToArray());
    }

    // Every story is of a fight or a bounty, so a peaceful game has none to tell
    private bool Silent => Ctx?.World.AdventureEnabled == false;

    public string? Tell()
    {
        var entries = Entries.ToArray();
        if (Silent || entries.Length == 0)
            return null;

        // The story told least often, the newest of those
        var index = 0;
        for (var i = 1; i < entries.Length; i++)
        {
            if (Told(entries[i]) < Told(entries[index]))
                index = i;
        }

        var story = Story(entries[index]);
        var rest = entries[index][entries[index].IndexOf('|')..];
        entries[index] = $"{Told(entries[index]) + 1}{rest}";
        Ctx!.State.Set("rumours", entries);
        return story;
    }

    public IReadOnlyList<string> Heard(int max) =>
        Silent ? Array.Empty<string>() : Entries.Take(max).Select(Story).ToList();

    private static int Told(string entry) => int.Parse(entry[..entry.IndexOf('|')]);

    private static string Story(string entry)
    {
        var parts = entry.Split('|', 4);
        var (told, who, kind, subject) = (int.Parse(parts[0]), parts[1], parts[2], parts[3]);
        var size = Math.Min(told, 2);

        return kind switch
        {
            "slew" => size switch
            {
                0 => $"{who} killed a {subject}.",
                1 => $"{who} fought off a whole pack of {ItemFormatter.Pluralize(subject)}, single-handed.",
                _ => $"{who} walked into a nest of a hundred {ItemFormatter.Pluralize(subject)} with a butter knife, and only {who} walked out."
            },
            "died" => size switch
            {
                0 => $"{who} was struck down by a {subject}.",
                1 => $"{who} was dragged off by a monstrous {subject} and came back pale as milk.",
                _ => $"{who} has died seven times, and the grave keeps handing {who} back."
            },
            _ => size switch
            {
                0 => $"{who} claimed the bounty '{subject}'.",
                1 => $"{who} saved the whole village over that '{subject}' business.",
                _ => $"There is talk of a statue to {who}, on account of '{subject}'."
            }
        };
    }
}
