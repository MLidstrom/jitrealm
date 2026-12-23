using System.Text.Json;

namespace JitRealm.Mud.Players;

/// <summary>Puts the saved state of a player back into their state store at login.</summary>
public static class PlayerStateRestore
{
    public static void Apply(IStateStore store, IReadOnlyDictionary<string, JsonElement>? saved)
    {
        if (saved is null) return;

        foreach (var (key, value) in saved)
        {
            // Lists and objects (friends, ignored, aliases) stay as JSON: the store turns them
            // into the type that is asked for. Leaving them out would erase them at the next save.
            object? converted = value.ValueKind switch
            {
                JsonValueKind.Number when value.TryGetInt32(out var i) => i,
                JsonValueKind.Number when value.TryGetInt64(out var l) => l,
                JsonValueKind.Number => value.GetDouble(),
                JsonValueKind.String => value.GetString(),
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Array or JsonValueKind.Object => value.Clone(),
                _ => null
            };

            if (converted is not null)
                store.Set(key, converted);
        }
    }
}
