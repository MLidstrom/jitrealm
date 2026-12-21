using JitRealm.Mud.AI;
using JitRealm.Mud.Network;

namespace JitRealm.Mud.Commands.Wizard;

/// <summary>
/// Wizard command to summon a player or NPC to the wizard's location.
/// </summary>
public class SummonCommand : WizardCommandBase
{
    public override string Name => "summon";
    public override string[] Aliases => Array.Empty<string>();
    public override string Usage => "summon <target>";
    public override string Description => "Bring a player or NPC to your location";

    public override async Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (!RequireArgs(context, args, 1))
            return;

        var targetRef = string.Join(" ", args);
        var wizardRoomId = context.GetPlayerLocation();

        if (wizardRoomId is null)
        {
            context.Output("You are not in a room.");
            return;
        }

        // Try to find target
        string? targetId = null;
        ISession? targetSession = null;
        bool isPlayer = false;

        // First, check if it's a player name
        targetSession = context.State.Sessions.GetByPlayerName(targetRef);
        if (targetSession?.PlayerId is not null)
        {
            targetId = targetSession.PlayerId;
            isPlayer = true;
        }

        // An ID is taken as it is
        if (targetId is null && (targetRef.Contains('#') || targetRef.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)))
            targetId = context.ResolveObjectId(targetRef);

        // A name or alias among everyone that exists, an exact one first: "tom" is Tom, wherever he is,
        // and not whoever near the wizard has "tom" in an alias (Lily is "Tom's daughter")
        if (targetId is null)
        {
            targetId = LivingFinder.Find(context.State, context.State.Objects!.ListInstanceIds(), targetRef,
                (_, obj) => obj is ILiving);
        }

        // Last, whatever the wizard carries or has in the room that the word is part of
        if (targetId is null)
            targetId = context.ResolveObjectId(targetRef);

        if (targetId is null)
        {
            context.Output($"Cannot find target: {targetRef}");
            return;
        }

        // Get target object
        var living = context.State.Objects?.Get<ILiving>(targetId);
        if (living is null)
        {
            context.Output($"{targetRef} is not a living entity.");
            return;
        }

        // Get current location
        var oldRoomId = context.State.Containers.GetContainer(targetId);
        if (oldRoomId == wizardRoomId)
        {
            context.Output($"{Names.For(living, NameStyle.Definite, null, true)} is already here.");
            return;
        }

        // Trigger OnLeave on old room
        if (oldRoomId is not null)
        {
            var oldRoom = context.State.Objects?.Get<IRoom>(oldRoomId);
            if (oldRoom is IOnLeave onLeave)
            {
                var oldCtx = context.CreateContext(oldRoomId);
                try
                {
                    onLeave.OnLeave(oldCtx, targetId);
                }
                catch
                {
                    // Ignore hook errors
                }
            }

            // The one summoned is told below
            // A player is told below; a living that is not one reads that it vanishes, in its own words
            MovementLines.Leave(context.State, targetId, oldRoomId, "$N $vvanish in a flash of light!",
                unseen: isPlayer ? [targetId] : null,
                heard: MovementLines.Magic(context.State, targetId, RoomEventType.Departure));
        }

        // Move target to wizard's room
        context.State.Containers.Move(targetId, wizardRoomId);

        // Trigger OnEnter on new room
        var wizardRoom = context.State.Objects?.Get<IRoom>(wizardRoomId);
        if (wizardRoom is IOnEnter onEnter)
        {
            var newCtx = context.CreateContext(wizardRoomId);
            try
            {
                onEnter.OnEnter(newCtx, targetId);
            }
            catch
            {
                // Ignore hook errors
            }
        }

        MovementLines.Arrive(context.State, targetId, wizardRoomId, "$N $vappear in a flash of light!",
            unseen: isPlayer ? [targetId, context.PlayerId] : [context.PlayerId],
            heard: MovementLines.Magic(context.State, targetId, RoomEventType.Arrival),
            own: $"$N $vappear in a flash of light, summoned by {context.Session.PlayerName}!");

        // Notify the summoned player
        if (isPlayer && targetSession is not null)
        {
            await targetSession.WriteLineAsync($"You have been summoned by {context.Session.PlayerName}!");
            await targetSession.WriteLineAsync("");

            // Show them the room
            if (wizardRoom is not null)
            {
                await targetSession.WriteLineAsync($"=== {wizardRoom.Name} ===");
                await targetSession.WriteLineAsync(wizardRoom.Description);
            }
        }

        context.Output($"You summon {Names.For(living, NameStyle.Definite)} to your location.");
    }
}
