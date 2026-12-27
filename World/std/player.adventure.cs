using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JitRealm.Mud;

// Bounties and sky magic: what a player can do anywhere.
public partial class PlayerBase
{
    private const int Finished = -1;

    private static readonly TimeSpan CastTime = TimeSpan.FromSeconds(2);

    public IReadOnlyList<LocalCommandInfo> LocalCommands => Ctx?.World.AdventureEnabled == false
        ? Array.Empty<LocalCommandInfo>()
        : new LocalCommandInfo[]
    {
        new("quest", new[] { "quests", "bounties" }, "quest [take <name> | drop <name>]", "Your bounties"),
        new("spells", Array.Empty<string>(), "spells", "What the sky offers right now"),
        new("cast", Array.Empty<string>(), "cast <spell> [target]", "Cast a spell"),
    };

    public Task HandleLocalCommandAsync(string command, string[] args, string playerId, IMudContext ctx)
    {
        switch (command)
        {
            case "quest": HandleQuest(args, ctx); break;
            case "spells":
                ctx.Act(Id, "$N $vstudy the sky spells.");
                ShowSpells(ctx);
                break;
            case "cast": Cast(args, ctx); break;
        }
        return Task.CompletedTask;
    }

    // === Bounties ===

    private static string BountyKey(Bounty bounty) => $"quest_{bounty.Id}";

    private void HandleQuest(string[] args, IMudContext ctx)
    {
        if (args.Length == 0)
        {
            ctx.Act(Id, "$N $vstudy the bounties.");
            ListBounties(ctx);
            return;
        }

        var bounty = args.Length == 2 ? Bounties.Find(args[1]) : null;
        var verb = args[0].ToLowerInvariant();
        if (bounty is null || (verb != "take" && verb != "drop"))
        {
            ctx.Notify(Id, "Usage: quest [take <name> | drop <name>]");
            return;
        }

        var key = BountyKey(bounty);
        if (ctx.State.Has(key) && ctx.State.Get<int>(key) == Finished)
        {
            ctx.Notify(Id, "You have already done that one.");
        }
        else if (verb == "drop")
        {
            ctx.Notify(Id, ctx.State.Remove(key) ? $"You give up on '{bounty.Title}'." : "You have not taken that bounty.");
        }
        else if (ctx.State.Has(key))
        {
            ctx.Notify(Id, "You have already taken that bounty.");
        }
        else if (!(ctx.World.GetObjectLocation(Id)?.StartsWith(bounty.Place, StringComparison.OrdinalIgnoreCase) ?? false))
        {
            ctx.Notify(Id, $"That bounty is taken at {bounty.Where}.");
        }
        else
        {
            ctx.State.Set(key, 0);
            // The one who gives it, when it is a person standing there, notices it is taken
            var giver = ctx.World.GetObjectLocation(Id) is { } roomId
                ? ctx.World.GetRoomContents(roomId).FirstOrDefault(other =>
                    ctx.World.GetObject<ILiving>(other) is { } living && living is not IPlayer &&
                    living.Aliases.Contains(bounty.From, StringComparer.OrdinalIgnoreCase))
                : null;
            ctx.Act(Id, $"$N $vtake a bounty from {bounty.From}.", giver, thing: bounty.Title, text: bounty.Pitch,
                own: "$N $vtake the bounty '$o'. $s");
        }
    }

    private void ListBounties(IMudContext ctx)
    {
        ctx.Notify(Id, "Bounties:");
        foreach (var bounty in Bounties.All)
        {
            var key = BountyKey(bounty);
            var status = !ctx.State.Has(key) ? "open"
                : ctx.State.Get<int>(key) == Finished ? "done"
                : $"{ctx.State.Get<int>(key)}/{bounty.Count}";
            var where = bounty.OnTheBoard ? "" : $" (from {bounty.From})";
            ctx.Notify(Id, $"  {bounty.Id,-8} {bounty.Title} [{status}] - {bounty.Experience} xp{where}");
        }
        ctx.Notify(Id, "Take one where it is offered: quest take <name> (the board is in the village square)");
    }

    public void RecordKill(string kind)
    {
        if (Ctx is not { } ctx)
            return;

        foreach (var bounty in Bounties.All)
        {
            var key = BountyKey(bounty);
            if (bounty.Target != kind || !ctx.State.Has(key))
                continue;

            var progress = ctx.State.Get<int>(key);
            if (progress == Finished)
                continue;

            if (++progress < bounty.Count)
            {
                ctx.State.Set(key, progress);
                ctx.Notify(Id, $"{bounty.Title}: {progress}/{bounty.Count}");
                continue;
            }

            ctx.State.Set(key, Finished);
            ctx.Notify(Id, $"Bounty complete: {bounty.Title}! You earn {bounty.Experience} experience and a purse of coins.");
            AwardExperience(bounty.Experience, ctx);
            Pay(ctx, bounty.Copper);
            ctx.World.GetDaemon<IRumourDaemon>("RUMOUR_D")?.Record(PlayerName, "quest", bounty.Title);
        }
    }

    private async void Pay(IMudContext ctx, int copper)
    {
        try { await ctx.AddCoinsAsync(Id, copper); }
        catch (Exception ex) { LogNpcProblem("Paying a bounty failed", ex); }
    }

    // === Sky magic ===

    private int MaxFocus => 20 + Level * 5;

    private int Focus(IMudContext ctx) =>
        ctx.State.Has("focus") ? Math.Min(ctx.State.Get<int>("focus"), MaxFocus) : MaxFocus;

    private void RecoverFocus(IMudContext ctx)
    {
        var focus = Focus(ctx);
        if (focus < MaxFocus)
            ctx.State.Set("focus", focus + 1);
    }

    private double SpellStrength(Spell spell, IMudContext ctx)
    {
        var roomId = ctx.World.GetObjectLocation(Id);
        var outdoors = roomId is not null && ctx.World.GetObject<IRoom>(roomId) is { IsOutdoors: true };
        var time = ctx.World.GetDaemon<ITimeDaemon>("TIME_D");
        var weather = ctx.World.GetDaemon<IWeatherDaemon>("WEATHER_D");
        var raining = weather?.IsRaining ?? false;

        return SkyMagic.Strength(spell.Name, outdoors,
            time?.IsDay ?? false, time?.IsNight ?? false,
            raining, raining && (weather?.IsDangerous ?? false));
    }

    private void ShowSpells(IMudContext ctx)
    {
        ctx.Notify(Id, $"Focus: {Focus(ctx)}/{MaxFocus}");
        foreach (var spell in SkyMagic.Spells)
        {
            var percent = (int)Math.Round(SpellStrength(spell, ctx) * 100);
            ctx.Notify(Id, $"  {spell.Name,-9} cost {spell.Cost,2}, now at {percent}% - {spell.Sky}");
        }
    }

    private void Cast(string[] args, IMudContext ctx)
    {
        var spell = args.Length > 0 ? SkyMagic.Find(args[0]) : null;
        if (spell is null)
        {
            ctx.Notify(Id, "Cast what? Type 'spells' to see what you can cast.");
            return;
        }

        if (!IsAlive)
            return;

        if (ctx.Clock.Now.UtcTicks - ctx.State.Get<long>("last_cast") < CastTime.Ticks)
        {
            ctx.Notify(Id, "You are still gathering yourself after the last spell.");
            return;
        }

        var focus = Focus(ctx);
        if (focus < spell.Cost)
        {
            ctx.Notify(Id, $"You cannot focus enough ({focus}/{spell.Cost}).");
            return;
        }

        string? targetId = null;
        if (spell.Effect == SpellEffect.Harm)
        {
            targetId = FindFoe(ctx, string.Join(" ", args.Skip(1)));
            if (targetId is null)
            {
                ctx.Notify(Id, "There is nothing like that here to cast it at.");
                return;
            }
        }

        ctx.State.Set("focus", focus - spell.Cost);
        ctx.State.Set("last_cast", ctx.Clock.Now.UtcTicks);

        var strength = SpellStrength(spell, ctx);
        var amount = (int)Math.Round((Random.Shared.Next(spell.Min, spell.Max + 1) + Level) * strength);

        if (targetId is null)
        {
            ctx.Act(Id, "$N $vdraw light down from the sky and $p wounds close.");
            ctx.HealTarget(Id, amount);
            ctx.Notify(Id, $"You mend {amount} HP.");
            return;
        }

        var target = ctx.World.GetObject<IFoe>(targetId)!;
        ctx.Act(Id, "$N $vhurl $o at $t!", targetId, thing: spell.Name, kind: HappeningKind.Combat);
        ctx.Notify(Id, $"Your {spell.Name} hits {Names.For(target, NameStyle.Definite)} for {amount}!");
        ctx.Attack(targetId);
        ctx.DealDamage(targetId, amount);
    }

    /// <summary>The named monster here, or without a name the first aggressive one.</summary>
    private string? FindFoe(IMudContext ctx, string name)
    {
        var roomId = ctx.World.GetObjectLocation(Id);
        if (roomId is null)
            return null;

        foreach (var id in ctx.World.GetRoomContents(roomId))
        {
            if (ctx.World.GetObject<IFoe>(id) is not { IsAlive: true } foe)
                continue;

            var wanted = name.Length == 0
                ? foe.IsAggressive
                : foe.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
                  || foe.Aliases.Any(a => a.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (wanted)
                return id;
        }
        return null;
    }
}
