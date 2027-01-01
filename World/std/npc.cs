using System;
using System.Collections.Generic;
using JitRealm.Mud;

/// <summary>
/// Base class for non-combat NPCs like shopkeepers, quest givers, etc.
/// These NPCs can talk, react to players, but generally don't fight.
/// </summary>
public abstract class NPCBase : LivingBase, IOnEnter, IPeaceful
{
    /// <summary>
    /// NPCs have high HP by default to make them hard to kill.
    /// Override if needed.
    /// </summary>
    public override int MaxHP => 1000;

    /// <summary>
    /// NPCs regenerate quickly.
    /// </summary>
    protected override int RegenAmount => 10;

    /// <summary>
    /// Greeting message when a player enters.
    /// Override to customize the greeting.
    /// Return null to skip greeting.
    /// </summary>
    public virtual string? GetGreeting(IPlayer player) => null;

    /// <summary>
    /// Called when something enters the same room as this NPC.
    /// Greets players if a greeting is defined.
    /// </summary>
    public virtual void OnEnter(IMudContext ctx, string whoId)
    {
        if (!IsAlive)
            return;

        // Check if the entering entity is a player
        var entering = ctx.World.GetObject<IPlayer>(whoId);
        if (entering is null)
            return;

        // A moment later, so that the newcomer has seen the room first
        ctx.CallOut(nameof(Greet), TimeSpan.FromSeconds(1), whoId);
    }

    /// <summary>Say the greeting, if the one who came in is still here.</summary>
    public void Greet(IMudContext ctx, string whoId)
    {
        if (!IsAlive || ctx.World.GetObject<IPlayer>(whoId) is not { } entering)
            return;
        if (ctx.World.GetObjectLocation(whoId) != ctx.World.GetObjectLocation(ctx.CurrentObjectId!))
            return;

        var greeting = GetGreeting(entering);
        if (!string.IsNullOrEmpty(greeting))
            ctx.Say(greeting);
    }

    /// <summary>
    /// What the signs and boards in this NPC's room say, for the prompt of one who works beside them
    /// and has to know it (a price list). Empty when there are none.
    /// </summary>
    protected string WrittenInRoom()
    {
        if (Ctx is null || Ctx.World.GetObjectLocation(Id) is not { } roomId)
            return "";

        var texts = new List<string>();
        foreach (var id in Ctx.World.GetRoomContents(roomId))
        {
            if (Ctx.World.GetObject<IReadable>(id) is { } readable)
                texts.Add(readable.ReadableText);
        }
        return string.Join("\n", texts);
    }

    /// <summary>
    /// NPCs don't really die - they just respawn immediately.
    /// Override to customize death behavior.
    /// </summary>
    public override void Die(string? killerId, IMudContext ctx)
    {
        ctx.Emote("staggers but remains standing!");
        FullHeal(ctx);
    }
}
