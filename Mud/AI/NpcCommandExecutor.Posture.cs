using JitRealm.Mud.Social;
using JitRealm.Mud.Spatial;

namespace JitRealm.Mud.AI;

/// <summary>Sitting down and getting up, by command and as told in an emote.</summary>
public sealed partial class NpcCommandExecutor
{
    /// <summary>
    /// Makes an NPC do what its emote says about sitting down and getting up, and returns the emote as it then
    /// holds: with the kind of seat that is there, and without what could not be done (no free seat, or it has
    /// just sat down). Empty when nothing is left to show. Every emote of every NPC goes through here. Players do
    /// it too, but their words are theirs: show those as they were written.
    /// </summary>
    /// <param name="interactorId">Whom it answers, or null when it acts of its own accord.</param>
    internal string WithPosture(string npcId, string emote, string? interactorId = null)
    {
        if (_state.Containers.GetContainer(npcId) is not { } roomId
            || _state.Objects?.Get<IMudObject>(npcId) is not ILiving npc
            // People use furniture; an animal sits as it likes
            || !UsesFurniture(npc))
            return emote;

        var words = emote.TrimEnd('.', '!', ' ');
        var parts = PostureEmote.Read(words);
        if (parts.All(p => p.Part == PosturePart.None))
            return emote;

        var may = !_state.Combat.IsInCombat(npcId) && Posture.PostureOf(_state, npcId) != BodyPosture.Asleep
            && (npc is IPlayer || interactorId is not null || !HasJustSatOrStood(npcId));
        var seat = _state.Seats.Of(npcId);
        var changed = false;
        var result = new List<(string, string?)>();
        foreach (var (joint, text, part) in parts)
        {
            var shown = text;
            if (part == PosturePart.GetsUp)
            {
                if (seat is null || changed || !may)
                    shown = null;
                else
                {
                    shown = PostureEmote.WithSeat(text, seat.Name);
                    Sitting.StandUp(_state, npcId, told: false);
                    changed = true;
                    seat = null;
                }
            }
            else if (part != PosturePart.None)
            {
                if (seat is null && !changed && may && SeatFor(npcId, roomId, words, interactorId) is { } free
                    && Sitting.On(_state, npcId, roomId, free, told: false) is null)
                {
                    changed = true;
                    seat = free;
                    shown = PostureEmote.WithSeat(text, free.Name);
                }
                else
                    // One who sits can lean back, but not sit down once more
                    shown = seat is null || part == PosturePart.SitsDown ? null : PostureEmote.WithSeat(text, seat.Name);
            }
            result.Add((joint, shown));
        }

        if (npc is IPlayer)
            return emote;
        if (changed)
            RememberSatOrStood(npcId);
        var told = PostureEmote.Join(result);
        return told.Length == 0 ? "" : told + emote[words.Length..].TrimEnd();
    }

    private static bool UsesFurniture(ILiving npc) =>
        npc is IHasAppearance || npc is ILlmNpc llm && llm.Capabilities.HasFlag(NpcCapabilities.CanManipulateItems);

    // The free seat that suits the words best: of the kind they name, close to what they name ("by the fire")
    private Seat? SeatFor(string npcId, string roomId, string words, string? interactorId)
    {
        var free = _state.Seats.FreeIn(roomId).ToList();
        if (PostureEmote.SeatNamed(words) is { } kind && free.Where(s => s.Name.Equals(kind, StringComparison.OrdinalIgnoreCase)).ToList() is { Count: > 0 } named)
            free = named;
        if (free.Count == 0)
            return null;

        var beside = PostureEmote.BesideWhat(words) is not { } what ? []
            : what.Split(' ')[0] is "him" or "her" or "them" && interactorId is not null && _state.Positions.Get(interactorId) is { } there ? [(there.X, there.Y)]
            : RoomTargets.Find(_state, roomId, npcId, what)?.Cells ?? [];
        return beside.Count > 0
            ? free.MinBy(s => beside.Min(c => Math.Max(Math.Abs(c.X - s.X), Math.Abs(c.Y - s.Y))))
            : _state.Seats.Nearest(npcId, roomId, free.Select(s => s.Name).Distinct().Count() == 1 ? free[0].Name : null);
    }

    private bool ExecuteSit(string npcId, string[] args, NpcCapabilities capabilities)
    {
        // A cat has no use for chairs
        if (!capabilities.HasFlag(NpcCapabilities.CanManipulateItems))
            return Fail("cannot sit on furniture");
        if (Sitting.On(_state, npcId, string.Join(" ", args)) is { } refusal)
            return Fail(refusal);
        RememberSatOrStood(npcId);
        return true;
    }

    private bool ExecuteStand(string npcId)
    {
        if (!Sitting.StandUp(_state, npcId))
            return Fail("already standing");
        RememberSatOrStood(npcId);
        return true;
    }

    /// <summary>How long an NPC that sat down or stood up stays so, unless it answers someone or leaves the room.</summary>
    public static readonly TimeSpan SettledTime = TimeSpan.FromMinutes(5);

    // Where and when each NPC last sat down or stood up
    private readonly Dictionary<string, (string RoomId, DateTimeOffset At)> _satOrStood = new(StringComparer.OrdinalIgnoreCase);

    private void RememberSatOrStood(string npcId)
    {
        if (_state.Containers.GetContainer(npcId) is { } roomId)
            _satOrStood[npcId] = (roomId, _clock.Now);
    }

    /// <summary>
    /// Whether an NPC sat down or stood up in this room a short while ago. Left to itself the model is asked for
    /// one step after another, and with nothing else to do it would sit and stand by turns.
    /// </summary>
    public bool HasJustSatOrStood(string npcId) =>
        _satOrStood.TryGetValue(npcId, out var last)
        && last.RoomId == _state.Containers.GetContainer(npcId)
        && _clock.Now - last.At < SettledTime;
}
