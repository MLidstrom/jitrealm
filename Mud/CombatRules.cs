namespace JitRealm.Mud;

/// <summary>
/// Who may attack whom. Every way of starting a fight asks here first.
/// </summary>
public static class CombatRules
{
    /// <summary>
    /// Why <paramref name="attackerId"/> may not attack <paramref name="targetId"/>, or null if it may.
    /// Wizards cannot be attacked, a peaceful living (<see cref="IPeaceful"/>) cannot be attacked
    /// except by a wizard, and a player cannot attack another player.
    /// </summary>
    public static string? RefusalReason(WorldState state, string attackerId, string targetId)
    {
        if (!state.AdventureEnabled)
            return "There is no fighting in Millbrook.";

        var target = state.Objects?.Get<ILiving>(targetId);
        var name = target is null ? "that" : Names.For(target, NameStyle.Definite);

        if (state.Sessions.GetByPlayerId(targetId)?.IsWizard == true)
            return "You cannot attack a wizard.";

        var attackerIsWizard = state.Sessions.GetByPlayerId(attackerId)?.IsWizard == true;
        if (target is IPeaceful && !attackerIsWizard)
            return $"You cannot bring yourself to attack {name}.";

        if (state.Objects?.Get<IPlayer>(attackerId) is not null && target is IPlayer)
            return "Fighting other players is not allowed.";

        return null;
    }
}
