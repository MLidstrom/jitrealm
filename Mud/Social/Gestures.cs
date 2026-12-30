using System.Text.RegularExpressions;
using JitRealm.Mud.AI;
using JitRealm.Mud.Spatial;

namespace JitRealm.Mud.Social;

/// <summary>
/// Livings do with their figures what the text says they do: whoever "glances toward the bench where her father
/// sits, then back at Mats" turns to the bench and a moment later to Mats, and whoever "ambles over to the well"
/// goes there. The first thing is done at once, before the room reads the text. Only what is in the room counts,
/// and no rule of the game asks. Sitting is <see cref="NpcCommandExecutor.WithPosture"/>. Game loop thread only.
/// </summary>
public sealed class Gestures
{
    /// <summary>How long one looks at something before one turns to the next.</summary>
    public static readonly TimeSpan LookTime = TimeSpan.FromSeconds(1.5);

    // A walk or a seat that takes longer than this has been forgotten
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);
    private const int MostSteps = 4;

    private sealed record Step(RoomTarget Target, bool Walk);
    private sealed class Doing(string roomId)
    {
        public string RoomId { get; } = roomId;
        public Queue<Step> Steps { get; } = new();
        public DateTimeOffset Next { get; set; }
        public DateTimeOffset GiveUp { get; set; }
    }

    private const RegexOptions Options = RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private const string Start = @"^(?:\w+ly\s+)*";
    private const string Ways = @"(?:(?:up|back|over|down|out|across|around|along|off|on|closer|nearer|straight|again|once more|\w+ly)\s+)*";

    private static readonly Regex Walks = new(
        Start + @"(?:(?:walks|steps|ambles|strolls|heads|moves|wanders|hurries|crosses|saunters|shuffles|pads|trots|marches|strides|rushes|runs|goes|comes|trudges|hastens|scurries|limps|drifts|makes\s+(?:her|his|its|their)\s+way|quickens\s+(?:her|his|its|their)\s+(?:step|steps|pace))\s+"
        + @"(?!out\b|off\b)" + Ways + @"(?:the\s+\w+\s+)?(?:to|toward|towards|for|beside)|approaches)\s+(?<what>.+)$", Options);

    private static readonly Regex Looks = new(
        @"\b(?:toward|towards)\s+(?<what>.+)$" +
        @"|\b(?:looks|glances|gazes|stares|peers|squints|smiles|grins|nods|waves|winks|frowns|scowls|glares|glowers|beams|points|gestures|shakes|laughs|chuckles|blinks|leers|gapes|jabs|jerks|warms|sniffs|hisses|meows|barks|growls|snaps|throws)\b.*?\b(?:at|after)\s+(?<what>.+)$" +
        @"|\b(?:nods|waves|turns|bows|curtsies|curtseys|whispers|speaks|calls|beckons|motions|signals|talks|points|gestures|raises|lifts|tips)\b.*?\bto\s+(?<what>.+)$" +
        @"|" + Start + @"(?:watches|eyes|studies|faces|regards|examines|inspects|reads|scans|admires|greets|hugs|pats|kisses|pokes|pinches|tickles|pets|strokes|embraces|observes|stokes|tends|wipes|polishes)\s+(?:(?:up|down)\s+)?(?<what>.+)$", Options);

    // "glances up as Mats comes in", when it says nothing else of where
    private static readonly Regex LooksAs = new(Start + @"(?:looks|glances|turns)\b.*?\bas\s+(?<what>.+)$", Options);

    // "..., then back at Mats" goes on with the look before it
    private static readonly Regex GoesOn = new("^" + Ways + @"(?:at|to|toward|towards)\s+(?<what>.+)$", Options);
    private static readonly Regex Denied = new(@"^(?:\w+\s+)?(?:nearly|almost|hardly|barely|never|no longer|does not|doesn't|refuses|away)\b|\baway from\b", Options);
    private static readonly Regex End = new(@"\s+(?:with|before|while|like|without|into|for|from|hoping|listening|until|as|because|(?:over|on)\s+(?:her|his|its|their)\s+shoulders?)\b.*$", Options);

    private readonly WorldState _state;
    private readonly Dictionary<string, Doing> _doing = new(StringComparer.OrdinalIgnoreCase);

    public Gestures(WorldState state)
    {
        _state = state;
        state.Containers.Left += (objectId, _) => _doing.Remove(objectId);
    }

    /// <summary>What the parts of an emote are aimed at, in order, and whether one goes there or only looks.</summary>
    public static List<(string What, bool Walk)> Read(string emote)
    {
        var aims = new List<(string, bool)>();
        var looked = false;
        foreach (var (_, text, _) in PostureEmote.Read(emote.TrimEnd('.', '!', ' ')))
        {
            if (Denied.IsMatch(text))
                continue;
            var walk = Walks.Match(text);
            var look = walk.Success ? walk : Looks.Match(text);
            if (!look.Success && looked)
                look = GoesOn.Match(text);
            if (!look.Success)
                look = LooksAs.Match(text);
            // A part between, such as "smiles", ends the look
            looked = look.Success && !walk.Success;
            if (look.Success && End.Replace(look.Groups["what"].Value, "") is { Length: > 1 } what)
                aims.Add((what, walk.Success));
        }
        return aims;
    }

    /// <summary>Does what the words say. Call before the room is told.</summary>
    public void Do(string id, string emote)
    {
        if (_state.Containers.GetContainer(id) is not { } roomId || _state.Positions.Get(id) is null)
            return;
        foreach (var (what, walk) in Read(emote))
            if (RoomTargets.Find(_state, roomId, id, what) is { } target)
                Add(id, roomId, new Step(target, walk));
    }

    /// <summary>Turns to someone, after what one is in the middle of.</summary>
    public void TurnTo(string id, string otherId)
    {
        if (_doing.ContainsKey(id) && _state.Containers.GetContainer(id) is { } roomId)
            Add(id, roomId, new Step(new RoomTarget(otherId, []), false));
        else
            Turning.Toward(_state, id, otherId);
    }

    private void Add(string id, string roomId, Step step)
    {
        var now = _state.Clock.Now;
        if (!_doing.TryGetValue(id, out var doing))
            _doing[id] = doing = new Doing(roomId) { Next = now, GiveUp = now + Patience };
        if (doing.Steps.Count >= MostSteps)
            return;
        doing.Steps.Enqueue(step);
        Go(id, doing);
    }

    /// <summary>Goes on with what is due. Call once every tick of the game loop, after the walks.</summary>
    public void Tick()
    {
        foreach (var (id, doing) in _doing.ToList())
            Go(id, doing);
    }

    private void Go(string id, Doing doing)
    {
        var now = _state.Clock.Now;
        if (_state.Containers.GetContainer(id) != doing.RoomId || now >= doing.GiveUp)
        {
            _doing.Remove(id);
            return;
        }
        // One who is on the way somewhere looks when it is there
        if (now < doing.Next || _state.Walks.IsWalking(id))
            return;
        if (!doing.Steps.TryDequeue(out var step))
        {
            _doing.Remove(id);
            return;
        }

        doing.GiveUp = now + Patience;
        doing.Next = now + LookTime;
        if (step.Walk)
        {
            Sitting.GetUpToWalk(_state, id, told: false);
            if (step.Target.LivingId is { } other)
                _state.Walks.Approach(id, other);
            else
                _state.Walks.ApproachThing(id, step.Target.Cells);
        }
        else if (step.Target.LivingId is { } seen)
            Turning.Toward(_state, id, seen);
        else
            Turning.Toward(_state, id, step.Target.Cells);
    }
}
