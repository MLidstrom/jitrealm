using System;
using System.Collections.Generic;
using System.Linq;
using JitRealm.Mud;

/// <summary>
/// Whether anyone pays this living attention. What it does of its own accord (a gesture, a whisper,
/// a greeting, talk while it works on a goal) needs an audience that has shown interest; answers to
/// someone who speaks to it do not. Plan: docs/plan_npc_attention_2026-12-20.md.
/// </summary>
public abstract partial class LivingBase
{
    /// <summary>How long (seconds) after a player last turned to this living it counts as attended.</summary>
    protected virtual double AttentionSeconds => 180.0;

    /// <summary>
    /// How many things (a greeting, a gesture) this living may do of its own accord for players who
    /// have just come into the room and have not yet turned to it.
    /// </summary>
    protected virtual int OpeningBids => 1;

    [KeepOnReload] private DateTime _lastAttentionAt = DateTime.MinValue;
    [KeepOnReload] private int _openingBidsLeft;
    [KeepOnReload] private HashSet<string> _knownAudience = new();

    /// <summary>A player did something aimed at this living: it is attended for a while.</summary>
    protected void NoteAttention(IMudContext ctx) => _lastAttentionAt = ctx.World.Now.UtcDateTime;

    /// <summary>Whether a player turned to this living lately.</summary>
    protected bool IsAttended(IMudContext ctx) =>
        (ctx.World.Now.UtcDateTime - _lastAttentionAt).TotalSeconds <= AttentionSeconds;

    /// <summary>
    /// Whether this living may do something of its own accord now: someone who can see it is there,
    /// and it is attended or has an opening bid left. Does not use the bid up.
    /// </summary>
    protected bool MayTakeInitiative(IMudContext ctx) => Initiative(ctx, use: false);

    /// <summary>Like <see cref="MayTakeInitiative"/>, and an opening bid is used up if that is what allowed it.</summary>
    protected bool TakeInitiative(IMudContext ctx) => Initiative(ctx, use: true);

    private bool Initiative(IMudContext ctx, bool use)
    {
        var audience = AudienceInRoom(ctx);
        var names = audience.Select(p => p.PlayerName).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Someone new has come in: they get a chance to be greeted
        if (names.Any(n => !_knownAudience.Contains(n)))
            _openingBidsLeft = OpeningBids;
        _knownAudience = names;

        if (names.Count == 0)
            return false;
        if (IsAttended(ctx))
            return true;
        if (_openingBidsLeft <= 0)
            return false;

        if (use)
            _openingBidsLeft--;
        return true;
    }

    // Keys of the player's own state, written by AwayStatus and Posture in the driver
    private const string AwayStateKey = "afk_since";
    private const string PostureStateKey = "posture";
    private const string PostureRoomStateKey = "posture_room";

    /// <summary>
    /// The players in this living's room who can notice it: not away from the keyboard and not asleep.
    /// </summary>
    protected IReadOnlyList<IPlayer> AudienceInRoom(IMudContext ctx)
    {
        var myId = ctx.CurrentObjectId;
        var roomId = myId is null ? null : ctx.World.GetObjectLocation(myId);
        return PlayersInRoom(ctx).Where(p =>
        {
            var state = ctx.World.GetStateStore(p.Id);
            if (state is null)
                return true;
            var asleep = state.Get<string>(PostureStateKey) == "asleep" && state.Get<string>(PostureRoomStateKey) == roomId;
            return !state.Has(AwayStateKey) && !asleep;
        }).ToList();
    }
}
