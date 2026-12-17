using System.Text.RegularExpressions;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// What happens in a room reaches those in it through <c>RoomNotifier</c> (or <c>ctx.Act</c>, <c>Say</c> and
/// <c>Emote</c>, which use it), so that players and NPCs perceive the same. These rules find code that
/// goes around it. A line that does so on purpose ends with <c>// room-channel: ok</c>.
/// </summary>
public class RoomChannelLintTests
{
    private static List<string> Find(string pattern, params string[] allowed)
    {
        var regex = new Regex(pattern);
        var found = new List<string>();
        foreach (var root in new[] { "Mud", "World" })
        {
            foreach (var file in Directory.EnumerateFiles(Path.Combine(Repository.Root, root), "*.cs", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(Repository.Root, file).Replace('\\', '/');
                if (allowed.Any(a => a.EndsWith('/') ? relative.StartsWith(a) : relative == a))
                    continue;

                var lines = File.ReadAllLines(file);
                for (var i = 0; i < lines.Length; i++)
                {
                    if (regex.IsMatch(lines[i]) && !lines[i].Contains("room-channel: ok"))
                        found.Add($"{relative}:{i + 1}: {lines[i].Trim()}");
                }
            }
        }

        return found;
    }

    private static void None(List<string> found, string rule) =>
        Assert.True(found.Count == 0, rule + "\n" + string.Join("\n", found));

    [Fact]
    public void OnlyTheChannelAndPrivateMessagesQueueText() =>
        None(
            Find(@"new MudMessage\(",
                "Mud/Perception/RoomNotifier.cs",
                "Mud/MudContext.cs",                          // Tell and Notify, to one player
                "Mud/Commands/Social/WhisperCommand.cs",
                "Mud/Social/ChatChannel.cs",
                "Mud/Social/MailActions.cs",
                "Mud/Social/PartyActions.cs"),
            "Publish a Happening instead of queuing a message:");

    [Fact]
    public void OnlyNetworkCodeAndPrivateRepliesWriteToASession() =>
        None(
            Find(@"\.WriteLineAsync\(",
                "Mud/Network/",
                "Mud/AI/NpcTraceManager.cs",                  // wizard tracing
                "Mud/Commands/Social/ReportCommands.cs",      // to the wizards
                "Mud/Commands/Utility/ColorsCommand.cs",      // to the one asking
                "Mud/Commands/Wizard/BanCommand.cs",          // to the one banned
                "Mud/Commands/Wizard/ShutdownCommand.cs",     // to everyone, wherever they are
                "Mud/Commands/Wizard/SummonCommand.cs"),      // to the one summoned
            "Text for those in a room goes through RoomNotifier:");

    [Fact]
    public void OnlyTheNotifierMakesALivingPerceive() =>
        None(
            Find(@"\.Perceive\(", "Mud/Perception/RoomNotifier.cs"),
            "Publish a Happening instead of calling Perceive:");

    [Fact]
    public void OnlyPerceiveHandsAnEventToAnObserver() =>
        None(
            Find(@"\.OnRoomEventAsync\(", "World/std/living.events.cs"),
            "Set Happening.Heard instead of calling OnRoomEventAsync:");

    [Fact]
    public void RoomCodeDoesNotTellEachPlayerByItself() =>
        None(
            Find(@"GetPlayersInRoom\(", "Mud/Security/", "World/std/living.ambient.cs"),
            "What the room should perceive is said with ctx.Act, Say or Emote:");
}
