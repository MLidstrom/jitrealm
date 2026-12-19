namespace JitRealm.Mud.Commands.Utility;

/// <summary>Help texts about a subject rather than one command, shown by <c>help &lt;topic&gt;</c>.</summary>
public static class HelpTopics
{
    private static readonly Dictionary<string, string> Topics = new(StringComparer.OrdinalIgnoreCase)
    {
        ["start"] = """
            === Welcome to Millbrook ===
            Millbrook is a village to spend time in with other people: talk, make friends, hear the villagers' stories.
            Nothing here is required of you.
            First steps:
              look                   see where you are and who is here
              say hello              speak to the room; the villagers answer
                                     (an AI service writes some answers, so it gets what you say)
              who                    see who else is online, and where
              go <direction>         walk; follow the path south to the village square,
                                     where signs show the inn, post office, smithy and store
            Bertram, the innkeeper at The Sleepy Dragon Inn, likes newcomers and knows the village.
            Type 'help social' for how to talk, make friends and write letters, and 'help' for every command.
            Quests, mysteries and building are there if you want them, and you can ignore them all.
            Type 'guide' to read this again.
            """,
        ["social"] = """
            === Meeting other people ===
            Talking:
              say <text>             speak to the room
                                     (what you say or do near some characters is sent to an AI
                                     service, possibly outside this server, to write their answers;
                                     they remember what they see and hear for about a week)
              tell <person> <text>   speak to one person in the room, who answers you
              ask <person> <question>  put a question to one person in the room
              whisper <player> <text>  a private message to a player anywhere
              shout <text>           be heard in nearby rooms
              emote <text>           do something, e.g. emote waves
              pose <text>            do something that stays next to your name until you clear it
              sit, sleep, stand      sit down (you cannot walk), fall asleep (you can do almost nothing), get up; a blow wakes you
            Finding each other:
              who                    who is online, and where
              join <friend>          go to a friend (they must have added you with friends add)
              mail                   at a post office only: letters, also to players who are away (mail send <player> <text>, mail read <number>; mail give <item> to <player> sends an item or coins, mail take <number> collects them)
              fame                   at the inn only: the board of longest-staying, farthest-come and oldest residents
              praise <player>        tell the village someone has been good (warn <player> for the opposite; once a day per player)
              reputation [player]    how the village thinks of you or of someone else
              friends                your friends and where they are (friends add <player>, friends remove <player>)
              chat <text>            talk to everyone who has the chat channel on (chat off to mute it)
              group                  play together: group invite <player>, accept, decline, leave, kick; gt <text> talks to the group
            About you:
              desc <text>            what others see when they look at you
              title <text>           shown after your name
              bio <text>             a longer story; others read it with profile <player>
            Peace and quiet:
              ignore <player>        stop hearing a player (unignore <player> to hear them again)
              report [<player>] <text>   tell the wizards about a problem or a player
            Etiquette: be kind, stay in character where the room calls for it, and ignore or report
            anyone who spoils it for you. Wizards can always reach you and cannot be ignored.
            Mysteries, building and adventure are optional. You never have to do them to be part of the village.
            """
    };

    public static IEnumerable<string> Names => Topics.Keys;

    public static string? Find(string name) => Topics.TryGetValue(name, out var text) ? text : null;
}
