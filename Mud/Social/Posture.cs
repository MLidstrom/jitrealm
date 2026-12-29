using JitRealm.Mud.Commands;

namespace JitRealm.Mud.Social;

/// <summary>How a player is placed: standing (the usual), sitting, or asleep.</summary>
public enum BodyPosture
{
    Standing,
    Sitting,
    Asleep
}

/// <summary>What a command needs of the one who types it.</summary>
public enum PostureNeeds
{
    /// <summary>Works in any posture, asleep too.</summary>
    Any,

    /// <summary>Works sitting or standing, not asleep. The usual. Whoever walks gets up first by itself.</summary>
    Awake
}

/// <summary>
/// <c>sit</c>, <c>sleep</c> and <c>stand</c>. The posture is kept in the player's own state, for the
/// room it was taken in (as a pose is). It ends when the player stands up, is hit, or logs in. A living that
/// is not a player has one only while it sits on a chair or a bench (<see cref="Sitting"/>).
/// </summary>
public static class Posture
{
    public const string StateKey = "posture";
    public const string RoomKey = "posture_room";

    public static BodyPosture Of(IReadOnlyStateStore state, string? roomId)
    {
        if (roomId is null || state.Get<string>(RoomKey) != roomId) return BodyPosture.Standing;
        return state.Get<string>(StateKey) switch
        {
            "sitting" => BodyPosture.Sitting,
            "asleep" => BodyPosture.Asleep,
            _ => BodyPosture.Standing
        };
    }

    public static void Set(IStateStore state, BodyPosture posture, string roomId)
    {
        if (posture == BodyPosture.Standing)
        {
            Clear(state);
            return;
        }

        state.Set(StateKey, posture == BodyPosture.Sitting ? "sitting" : "asleep");
        state.Set(RoomKey, roomId);
    }

    public static void Clear(IStateStore state)
    {
        state.Remove(StateKey);
        state.Remove(RoomKey);
    }

    /// <summary>Ends the posture of someone, who lets go of the seat they have.</summary>
    public static void End(WorldState state, string id)
    {
        Clear(state.CreateContext(id).State);
        state.Seats.Leave(id);
    }

    /// <summary>"sitting" or "asleep", or null for someone who is standing.</summary>
    public static string? Word(BodyPosture posture) => posture switch
    {
        BodyPosture.Sitting => "sitting",
        BodyPosture.Asleep => "asleep",
        _ => null
    };

    /// <summary>The line that says why a command cannot be done now, or null when it can.</summary>
    public static string? Refusal(BodyPosture posture, PostureNeeds needs) => (posture, needs) switch
    {
        (BodyPosture.Asleep, PostureNeeds.Awake) => "You are asleep. Type 'stand' to wake up.",
        _ => null
    };

    /// <summary>
    /// The refusal for <paramref name="command"/> typed by <paramref name="playerId"/>, or null. Wizards are
    /// never stopped, so that a posture cannot lock one out of their work.
    /// </summary>
    public static string? RefusalFor(WorldState state, ICommand command, string playerId, bool isWizard)
    {
        if (isWizard) return null;
        return Refusal(PostureOf(state, playerId), command.PostureNeeded);
    }

    public static BodyPosture PostureOf(WorldState state, string playerId) =>
        Of(state.CreateContext(playerId).State, state.Containers.GetContainer(playerId));

    /// <summary>
    /// Someone who is hit, or who starts a fight, gets to their feet. The others in the room see it.
    /// </summary>
    public static void StandForFight(WorldState state, string playerId, string? opponentId, Action<string, string> send)
    {
        if (state.Objects?.Get<ILiving>(playerId) is null) return;

        var posture = PostureOf(state, playerId);
        if (posture == BodyPosture.Standing) return;

        var ctx = state.CreateContext(playerId);
        End(state, playerId);

        if (posture == BodyPosture.Asleep && opponentId is not null)
        {
            var name = Names.ForId(state, opponentId, NameStyle.Definite);
            send(playerId, $"{Grammar.Capitalize(Grammar.Possessive(name))} attack wakes you!");
        }

        ctx.Act(playerId, posture == BodyPosture.Asleep ? "$N $vwake up and $vstand up." : "$N $vget to $p feet.");
    }
}
