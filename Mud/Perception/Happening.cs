using JitRealm.Mud.AI;

namespace JitRealm.Mud;

/// <summary>What sort of thing happened, so that a living can choose what to do about it.</summary>
public enum HappeningKind
{
    Speech,
    Action,
    Movement,
    Item,
    Combat,
    Death,

    /// <summary>The sounds and movements of a room or a thing, with nobody doing them.</summary>
    Ambient
}

/// <summary>
/// Something that can be perceived in a room. The line is a template (<see cref="MessageTemplate"/>)
/// that each living reads in its own way.
/// </summary>
public sealed record Happening
{
    public required HappeningKind Kind { get; init; }

    public required string RoomId { get; init; }

    /// <summary>For example "$N $vsmile at $t." Written by code, never by a player or a model.</summary>
    public required string Template { get; init; }

    /// <summary>Who does it, when somebody does.</summary>
    public string? ActorId { get; init; }

    public string? TargetId { get; init; }

    /// <summary>What it is done with, with its article or number ("a loaf of bread", "5 arrows").</summary>
    public string? Object { get; init; }

    /// <summary>What a player or a model wrote. Put in where the template has $s, exactly as it is.</summary>
    public string? Text { get; init; }

    /// <summary>The words for the one doing it, where changing person is not enough.</summary>
    public string? OwnTemplate { get; init; }

    /// <summary>The words for the one it is done to, where changing person is not enough.</summary>
    public string? TargetTemplate { get; init; }

    /// <summary>
    /// The text as it reads for some who are named in it ("you" instead of their name). It counts as
    /// aimed at them.
    /// </summary>
    public IReadOnlyDictionary<string, string>? TextByViewer { get; init; }

    /// <summary>
    /// The happening as a living decides about it: what sort of event, who by and in which words.
    /// Null when nobody is asked to react. What a player does with an action or an item gets one by
    /// itself.
    /// </summary>
    public RoomEvent? Heard { get; init; }

    /// <summary>Another version of <see cref="Heard"/> for those it is aimed at.</summary>
    public IReadOnlyDictionary<string, RoomEvent>? HeardByViewer { get; init; }

    /// <summary>Those who get no line of this, because they are told in another way.</summary>
    public IReadOnlyCollection<string>? Unseen { get; init; }
}

/// <summary>A happening as one living perceives it.</summary>
public sealed record Perception
{
    public required HappeningKind Kind { get; init; }

    /// <summary>The line this living sees: "You smile." or "Mats smiles."</summary>
    public required string Line { get; init; }

    public required DateTimeOffset At { get; init; }

    public required string RoomId { get; init; }

    public string? ActorId { get; init; }

    public string? TargetId { get; init; }

    public string? Text { get; init; }

    /// <summary>What to react to, or null if this is only to be taken note of.</summary>
    public RoomEvent? Event { get; init; }

    /// <summary>This living did it.</summary>
    public bool IsOwn { get; init; }

    /// <summary>It was done to this living.</summary>
    public bool IsAimedAtMe { get; init; }
}

/// <summary>Something that perceives what happens where it is. Every <see cref="ILiving"/> does.</summary>
public interface IPerceiver
{
    /// <summary>
    /// Called on the game loop for each happening in the room. Take note and return: never wait for a
    /// model, a database or a player here.
    /// </summary>
    void Perceive(Perception perception, IMudContext ctx) { }
}

/// <summary>
/// A room where nobody perceives anything, such as where the dead wait to return or a shop keeps
/// its stock.
/// </summary>
public interface IQuietRoom : IRoom;
