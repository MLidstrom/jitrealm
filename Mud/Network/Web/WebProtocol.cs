using System.Text.Json;
using System.Text.Json.Serialization;

namespace JitRealm.Mud.Network.Web;

/// <summary>
/// Protocol version 1: JSON text frames over <c>/ws</c>. Every message has a <c>type</c>; unknown
/// fields are ignored.
/// </summary>
public static class WebProtocol
{
    public const int Version = 1;
    public const string SubProtocol = "jitrealm.v1";

    /// <summary>The largest message a client may send, and the longest command line.</summary>
    public const int MaxClientMessageBytes = 8 * 1024;
    public const int MaxInputLength = 1024;

    // Close codes
    public const int CloseNormal = 1000;
    public const int CloseGoingAway = 1001;
    public const int CloseUnsupported = 1003;
    public const int ClosePolicy = 1008;
    public const int CloseTooBig = 1009;
    public const int CloseOverloaded = 1013;
    public const int CloseNotAuthenticated = 4001;
    public const int CloseForbidden = 4003;
    public const int CloseLoginTimeout = 4008;

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static byte[] Encode<T>(T message) => JsonSerializer.SerializeToUtf8Bytes(message, Json);
}

// Server to client
public sealed record AuthMessage(string PlayerName, bool IsWizard, IReadOnlyList<string> Features)
{
    public string Type => "auth";
    public int Protocol => WebProtocol.Version;
}

public sealed record OutputMessage(string Text)
{
    public string Type => "output";
}

public sealed record StateMessage(int Revision, JsonElement State)
{
    public string Type => "state";
}

/// <summary>The room as a scene, or null when the room the player is in has none.</summary>
public sealed record SceneMessage([property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] Scene? Scene)
{
    public string Type => "scene";
}

/// <summary>What has changed in the scene since the last message. Absent lists mean no change.</summary>
public sealed record SceneUpdateMessage(
    IReadOnlyList<SceneEntity>? Entered,
    IReadOnlyList<string>? Left,
    IReadOnlyList<SceneMove>? Moved,
    IReadOnlyList<SceneEntity>? Changed,
    string? Sky,
    double? Ambient,
    IReadOnlyList<SceneLeave>? Leaving = null,
    string? Weather = null)
{
    public string Type => "scene_update";
}

/// <summary>Something said aloud, to be shown over the one who said it.</summary>
public sealed record BubbleMessage(string ActorId, string Text)
{
    public string Type => "bubble";
}

// Client to server: walk to a cell (and through the exit of that door), or one step on the grid; or sit down there; or turn "left" or "right"
public sealed record WalkRequest(int X, int Y, string? Exit, string? Direction, bool Sit = false, string? Turn = null);

/// <summary>
/// How the player's own figure looks without what they wear, and all that can be chosen for it.
/// <c>First</c> is true when they have not chosen yet and were not the ones to ask.
/// </summary>
public sealed record AppearanceMessage(string Look, bool First, IReadOnlyList<AppearancePart> Parts)
{
    public string Type => "appearance";
}

/// <summary>One key of the look, such as "hair": what there is, and the colours it can have.</summary>
public sealed record AppearancePart(string Key, IReadOnlyList<AppearanceOption> Options, IReadOnlyList<string> Colours);

/// <param name="Colours">How many colours it takes.</param>
public sealed record AppearanceOption(string Name, int Colours);

// Client to server: a look to have; or not wanting to choose one; or neither, to be told what there is
public sealed record AppearanceRequest(string? Look, bool Skip);

/// <summary>The next line typed is a password (or no longer is): the client hides it.</summary>
public sealed record InputModeMessage(bool Secret)
{
    public string Type => "input_mode";
}

public sealed record ErrorMessage(string Code, string Message)
{
    public string Type => "error";
}

public sealed record PongMessage(JsonElement? T)
{
    public string Type => "pong";
}

/// <summary>Why the connection is about to be closed.</summary>
public sealed record CloseMessage(int Code, string Reason)
{
    public string Type => "close";
}
