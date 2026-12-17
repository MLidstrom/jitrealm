using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud;

/// <summary>
/// The one way something that happens in a room reaches those in it. Every living there gets the
/// happening in its own words; a player sees the line, and <see cref="IPerceiver.Perceive"/> lets
/// each living take note of it.
/// </summary>
public sealed class RoomNotifier(WorldState state)
{
    // A living that answers what it perceives could otherwise go on for ever
    private const int MaxDepth = 3;

    private readonly Queue<(Happening Happening, int Depth)> _queue = new();
    private bool _delivering;
    private int _depth;

    /// <summary>
    /// Happenings are delivered one at a time in the order they come, also those caused by someone
    /// perceiving an earlier one. Call on the game loop.
    /// </summary>
    public void Publish(Happening happening)
    {
        var depth = _delivering ? _depth + 1 : 0;
        if (depth > MaxDepth)
        {
            Log.For("Perception").LogWarning("Dropped a chain of happenings in {Room}: {Template}", happening.RoomId, happening.Template);
            return;
        }

        _queue.Enqueue((happening, depth));
        if (_delivering)
            return;

        _delivering = true;
        try
        {
            while (_queue.TryDequeue(out var next))
            {
                _depth = next.Depth;
                Deliver(next.Happening);
            }
        }
        finally
        {
            _delivering = false;
        }
    }

    private void Deliver(Happening happening)
    {
        if (state.Objects is null || state.Objects.Get<IRoom>(happening.RoomId) is IQuietRoom)
            return;

        var at = state.Clock.Now;
        foreach (var id in state.Containers.GetContents(happening.RoomId).ToList())
        {
            if (state.Objects.Get<IMudObject>(id) is not ILiving living)
                continue;

            var isOwn = id == happening.ActorId;
            var isTarget = id == happening.TargetId;
            var line = MessageText.Clean(MessageTemplate.Render(
                happening.Template, isOwn, isTarget,
                NameOf(happening.ActorId, id), NameOf(happening.TargetId, id),
                happening.Object, happening.Text));

            // The line goes the way all game text to a player goes, so the order is kept and
            // the player's ignore list applies
            if (state.Sessions.GetByPlayerId(id) is not null)
                state.Messages.Enqueue(new MudMessage(happening.ActorId ?? happening.RoomId, id, MessageType.Notice, line, null));

            try
            {
                living.Perceive(new Perception
                {
                    Kind = happening.Kind,
                    Line = line,
                    At = at,
                    RoomId = happening.RoomId,
                    ActorId = happening.ActorId,
                    TargetId = happening.TargetId,
                    Text = happening.Text,
                    IsOwn = isOwn,
                    IsAimedAtMe = isTarget
                }, state.CreateContext(id));
            }
            catch (Exception ex)
            {
                Log.For("Perception").LogWarning(ex, "{LivingId} failed to perceive {Line}", id, line);
            }
        }
    }

    private string NameOf(string? id, string viewerId) =>
        id is null ? "" : Names.ForId(state, id, NameStyle.Definite, viewerId);
}
