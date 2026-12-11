using System;
using System.Collections.Generic;
using JitRealm.Mud;

/// <summary>
/// Base class for monsters and aggressive creatures.
/// An aggressive monster attacks players who stay in its room. A dead monster drops its loot,
/// leaves the world and comes back home after RespawnDelaySeconds.
/// </summary>
public abstract class MonsterBase : LivingBase, IOnDeath, IHasEquipment, IFoe
{
    /// <summary>Where dead monsters wait to return.</summary>
    private const string Limbo = "Rooms/limbo.cs";

    private string? _preyId;
    private DateTimeOffset _preySince;

    /// <summary>
    /// Experience points awarded when this monster is killed.
    /// </summary>
    public virtual int ExperienceValue => MaxHP;

    /// <summary>
    /// Whether this monster attacks players on sight. Override to make the monster passive.
    /// </summary>
    public virtual bool IsAggressive => true;

    /// <summary>
    /// Delay before attacking a player who is there (in seconds).
    /// Gives players a moment to react.
    /// </summary>
    public virtual int AggroDelaySeconds => 2;

    /// <summary>
    /// Time until respawn after death (in seconds).
    /// </summary>
    public virtual int RespawnDelaySeconds => 60;

    /// <summary>Money left behind, in copper.</summary>
    public virtual int LootCopper => 0;

    /// <summary>Items that may be left behind, each with its chance in percent.</summary>
    public virtual IReadOnlyList<(string Blueprint, int Chance)> Loot => Array.Empty<(string, int)>();

    protected virtual string DeathCry => "lets out a dying shriek!";

    protected virtual string ReturnMessage => "emerges from the shadows.";

    /// <summary>
    /// Natural armor class from tough skin, scales, etc.
    /// </summary>
    public virtual int TotalArmorClass => 0;

    /// <summary>
    /// Natural weapon damage from claws, fangs, etc.
    /// </summary>
    public virtual (int min, int max) WeaponDamage => (1, 3);

    public override void Heartbeat(IMudContext ctx)
    {
        base.Heartbeat(ctx);

        if (!IsAlive)
        {
            // Time of death is state, so a monster also returns after a server restart
            var diedAt = ctx.State.Get<long>("died_at");
            if (diedAt == 0)
                ctx.State.Set("died_at", ctx.Clock.Now.UtcTicks);
            else if (ctx.Clock.Now.UtcTicks - diedAt >= TimeSpan.FromSeconds(RespawnDelaySeconds).Ticks)
                Respawn(ctx);
            return;
        }

        var roomId = ctx.World.GetObjectLocation(Id);
        if (roomId is null || roomId == Limbo)
            return;

        if (!ctx.State.Has("home_room"))
            ctx.State.Set("home_room", roomId);

        Hunt(ctx, roomId);
    }

    private void Hunt(IMudContext ctx, string roomId)
    {
        var prey = IsAggressive ? FindPrey(ctx, roomId) : null;
        if (prey is null)
        {
            _preyId = null;
            return;
        }

        if (prey != _preyId)
        {
            _preyId = prey;
            _preySince = ctx.Clock.Now;
            ctx.Notify(prey, $"{Capitalised(ShortDescription)} snarls at you!");
        }

        // Attack is false while the fight is already on
        if (ctx.Clock.Now - _preySince >= TimeSpan.FromSeconds(AggroDelaySeconds) && ctx.Attack(prey))
            ctx.Notify(prey, $"{Capitalised(ShortDescription)} attacks you!");
    }

    private string? FindPrey(IMudContext ctx, string roomId)
    {
        foreach (var id in ctx.World.GetRoomContents(roomId))
        {
            if (ctx.World.GetObject<IPlayer>(id) is { IsAlive: true })
                return id;
        }
        return null;
    }

    /// <summary>
    /// Called when the monster dies: credit the killer, then drop the loot and leave.
    /// </summary>
    public virtual void OnDeath(string? killerId, IMudContext ctx)
    {
        ctx.State.Set("hp", 0);
        ctx.State.Set("died_at", ctx.Clock.Now.UtcTicks);
        _preyId = null;

        ctx.Emote(DeathCry);

        if (killerId is not null)
            Credit(killerId, ctx);

        // After this tick, so that the death is announced in the room first
        ctx.CallOut(nameof(Fall), TimeSpan.Zero);
    }

    private void Credit(string killerId, IMudContext ctx)
    {
        var killer = ctx.World.GetObject<IAdventurer>(killerId);
        if (killer is null)
            return;

        var weaponId = ctx.World.GetEquippedInSlot(killerId, EquipmentSlot.MainHand);
        var weapon = weaponId is null ? null : ctx.World.GetObject<IRemembersKills>(weaponId);
        if (weapon?.RecordKill(Name) is { } change)
            ctx.Notify(killerId, change);

        killer.RecordKill(Name);
        ctx.World.GetDaemon<IRumourDaemon>("RUMOUR_D")?.Record(killer.PlayerName, "slew", Name);
    }

    /// <summary>Drop what the monster carried and take it out of the room.</summary>
    public async void Fall(IMudContext ctx)
    {
        try
        {
            var roomId = ctx.World.GetObjectLocation(Id);
            if (roomId is null || roomId == Limbo || IsAlive)
                return;

            var dropped = new List<string>();
            if (LootCopper > 0)
            {
                await ctx.AddCoinsAsync(roomId, LootCopper);
                dropped.Add("a few coins");
            }

            foreach (var (blueprint, chance) in Loot)
            {
                if (Random.Shared.Next(100) >= chance)
                    continue;

                var itemId = await ctx.SpawnAsync(blueprint, roomId);
                if (itemId is not null && ctx.World.GetObject<IItem>(itemId) is { } item)
                    dropped.Add(item.ShortDescription);
            }

            if (dropped.Count > 0)
                TellRoom(ctx, roomId, $"{Capitalised(ShortDescription)} drops {string.Join(", ", dropped)}.");

            ctx.Move(Id, Limbo);
        }
        catch (Exception ex)
        {
            LogNpcProblem("Dropping loot failed", ex);
        }
    }

    /// <summary>
    /// Bring the monster back, at home.
    /// </summary>
    public virtual void Respawn(IMudContext ctx)
    {
        FullHeal(ctx);
        ctx.State.Remove("died_at");

        var home = ctx.State.Get<string>("home_room");
        if (home is null)
            return;

        if (ctx.World.GetObjectLocation(Id) != home)
            ctx.Move(Id, home);

        TellRoom(ctx, home, $"{Capitalised(ShortDescription)} {ReturnMessage}");
    }

    private static void TellRoom(IMudContext ctx, string roomId, string message)
    {
        foreach (var id in ctx.World.GetRoomContents(roomId))
        {
            if (ctx.World.GetObject<IPlayer>(id) is not null)
                ctx.Notify(id, message);
        }
    }

    private static string Capitalised(string text) =>
        text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    // Wandering is handled by LivingBase.TryWander() which actually moves the NPC
    // Just override WanderChance in subclasses to enable (e.g., override int WanderChance => 10; for 10% chance)
}
