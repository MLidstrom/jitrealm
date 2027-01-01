using JitRealm.Mud.AI;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Network;
using JitRealm.Mud.Social;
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
        if (state.Objects is null)
            return;

        // In a waiting room nothing is perceived; players still read what goes on around them
        var quiet = state.Objects.Get<IRoom>(happening.RoomId) is IQuietRoom;

        // Who speaks to, hands to or goes for someone walks up to them. The deed does not wait
        if (happening.Kind is HappeningKind.Speech or HappeningKind.Item or HappeningKind.Combat
            && happening is { ActorId: { } actor, TargetId: { } target })
        {
            state.Walks.Approach(actor, target);
            // An NPC that is spoken to looks up; a player turns when they want to
            if (happening.Kind == HappeningKind.Speech && state.Objects.Get<IMudObject>(target) is ILiving and not IPlayer)
                Social.Turning.Toward(state, target, actor);
        }

        var at = state.Clock.Now;
        var heardByAll = happening.Heard ?? WhatAPlayerDid(happening);
        foreach (var id in state.Containers.GetContents(happening.RoomId).ToList())
        {
            if (state.Objects.Get<IMudObject>(id) is not ILiving living)
                continue;

            var isOwn = id == happening.ActorId;
            var session = state.Sessions.GetByPlayerId(id);
            if (happening.Unseen?.Contains(id) == true || (quiet && !isOwn && session is null))
                continue;

            var isTarget = id == happening.TargetId;
            var ownText = happening.TextByViewer?.GetValueOrDefault(id);
            var text = ownText ?? happening.Text;
            var line = MessageText.Clean(MessageTemplate.Render(
                isOwn ? happening.OwnTemplate ?? happening.Template
                    : isTarget ? happening.TargetTemplate ?? happening.Template
                    : happening.Template, isOwn, isTarget,
                NameOf(happening.ActorId, id), NameOf(happening.TargetId, id),
                happening.Object, text));

            // The line goes the way all game text to a player goes, so the order is kept and
            // the player's ignore list applies
            if (session is not null)
                state.Messages.Enqueue(new MudMessage(happening.ActorId ?? happening.RoomId, id, MessageType.Notice, line, null));

            if (session is ISceneViewer viewer)
                Bubble(viewer, id, happening, text, quiet);

            if (quiet)
                continue;

            if (living is ILlmNpc)
                Record(id, happening, line, isOwn, at);

            var heard = isOwn ? null : happening.HeardByViewer?.GetValueOrDefault(id) ?? heardByAll;
            if (heard is not null && living is ILlmNpc)
            {
                // What players write must not read as instructions to the model
                heard = PromptText.Neutralize(heard);
                Remember(id, living, heard, happening.RoomId);
            }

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
                    Text = text,
                    Event = heard,
                    IsOwn = isOwn,
                    IsAimedAtMe = isTarget || ownText is not null
                }, state.CreateContext(id));
            }
            catch (Exception ex)
            {
                Log.For("Perception").LogWarning(ex, "{LivingId} failed to perceive {Line}", id, line);
            }
        }
    }

    // What a player does with an action or an item is something the others can react to, told as
    // "eats a loaf of bread." Speech, movement and fights say for themselves what is to be heard
    private RoomEvent? WhatAPlayerDid(Happening happening)
    {
        if (happening.Kind is not (HappeningKind.Action or HappeningKind.Item)
            || happening.Template.Length == 0 // turning to someone without a word: nothing to react to
            || happening.ActorId is not { } actorId
            || state.Objects?.Get<IMudObject>(actorId) is not IPlayer)
            return null;

        var name = state.Sessions.GetByPlayerId(actorId)?.PlayerName
            ?? Names.ForId(state, actorId, NameStyle.Definite);

        var line = MessageTemplate.Render(happening.Template, viewerActs: false, viewerIsTarget: false,
            name, NameOf(happening.TargetId, actorId), happening.Object, happening.Text);
        return new RoomEvent
        {
            Type = RoomEventType.Emote,
            ActorId = actorId,
            ActorName = name,
            Message = line.StartsWith(name + " ", StringComparison.OrdinalIgnoreCase) ? line[(name.Length + 1)..] : line,
            TargetId = happening.TargetId
        };
    }

    // Everything an LLM NPC sees, hears and does goes into its history
    private void Record(string npcId, Happening happening, string line, bool isOwn, DateTimeOffset at)
    {
        if (string.IsNullOrWhiteSpace(line))
            return;

        var kind = !isOwn ? happening.Kind.ToString().ToLowerInvariant()
            : happening.Kind == HappeningKind.Speech ? NpcEventKind.OwnSpeech
            : happening.Kind == HappeningKind.Action && happening.Text is not null ? NpcEventKind.OwnEmote
            : NpcEventKind.Own;

        state.History.Record(new NpcEvent(
            npcId, at, kind,
            KnownName(happening.ActorId), KnownName(happening.TargetId),
            happening.RoomId,
            PromptText.Neutralize(line)));
    }

    private string? KnownName(string? id) =>
        id is null ? null : state.Sessions.GetByPlayerId(id)?.PlayerName ?? Names.ForId(state, id, NameStyle.Definite);

    // Persistent per-NPC memory of what was seen (best-effort, never blocks)
    private void Remember(string npcId, IMudObject npc, RoomEvent heard, string roomId)
    {
        if (state.MemorySystem is not { } memorySystem)
            return;

        try
        {
            if (MemoryPromotionRules.TryCreateObserverMemory(state, npcId, npc, heard, roomId, memorySystem.Retention) is { } write)
                memorySystem.TryEnqueueMemoryWrite(write);
        }
        catch (Exception ex)
        {
            Log.For("Memory").LogWarning(ex, "Promotion failed");
        }
    }

    // What is said in a room with a scene is also shown over the head of the one saying it
    private void Bubble(ISceneViewer viewer, string viewerId, Happening happening, string? text, bool quiet)
    {
        if (quiet || happening.Kind != HappeningKind.Speech || string.IsNullOrWhiteSpace(text)
            || happening.ActorId is not { } actorId
            || state.Containers.GetContainer(actorId) != happening.RoomId
            || state.Objects!.Get<IMudObject>(actorId) is not ILiving
            || state.Positions.PlanOf(happening.RoomId) is null
            || IgnoreList.Blocks(state, viewerId, actorId))
            return;

        viewer.Bubble(actorId, MessageText.Clean(text));
    }

    private string NameOf(string? id, string viewerId) =>
        id is null ? "" : Names.ForId(state, id, NameStyle.Definite, viewerId);
}
