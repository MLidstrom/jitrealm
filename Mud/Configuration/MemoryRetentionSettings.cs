namespace JitRealm.Mud.Configuration;

/// <summary>
/// How long each kind of NPC memory is kept. 0 keeps that kind forever.
/// </summary>
public sealed class MemoryRetentionSettings
{
    /// <summary>How long the history of what an NPC has seen and heard is kept (0 = forever).</summary>
    public int EventDays { get; set; } = 7;
    public int ConversationDays { get; set; } = 7;
    public int CombatDays { get; set; } = 90;
    public int WitnessedDeathDays { get; set; } = 180;
    public int GiftReceivedDays { get; set; } = 180;
    public int WitnessedCombatDays { get; set; } = 7;
    public int InteractionDays { get; set; } = 7;

    /// <summary>
    /// When a memory of this kind written at <paramref name="now"/> expires, or null if it never does.
    /// </summary>
    public DateTimeOffset? ExpiresAt(string kind, DateTimeOffset now)
    {
        var lifetime = kind switch
        {
            "conversation" => TimeSpan.FromDays(ConversationDays),
            "combat" => TimeSpan.FromDays(CombatDays),
            "witnessed_death" => TimeSpan.FromDays(WitnessedDeathDays),
            "gift_received" => TimeSpan.FromDays(GiftReceivedDays),
            "witnessed_combat" => TimeSpan.FromDays(WitnessedCombatDays),
            "interaction" => TimeSpan.FromDays(InteractionDays),
            _ => TimeSpan.Zero
        };

        return lifetime > TimeSpan.Zero ? now + lifetime : null;
    }
}
