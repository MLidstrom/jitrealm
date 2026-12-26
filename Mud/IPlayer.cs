namespace JitRealm.Mud;

/// <summary>
/// Interface for player objects. Players are world objects that extend ILiving
/// and represent actual connected players in the game.
/// </summary>
public interface IPlayer : ILiving, IHasInventory, IHasEquipment
{
    /// <summary>
    /// The player's display name.
    /// </summary>
    string PlayerName { get; }

    /// <summary>
    /// When the player last logged in.
    /// </summary>
    DateTimeOffset LastLogin { get; }

    /// <summary>
    /// Total time played in this session (since last login).
    /// </summary>
    TimeSpan SessionTime { get; }

    /// <summary>
    /// Total time played across all sessions.
    /// </summary>
    TimeSpan TotalPlaytime { get; }

    /// <summary>
    /// Set the player's name. Called at login.
    /// </summary>
    void SetPlayerName(string name, IMudContext ctx);

    /// <summary>
    /// Current experience points.
    /// </summary>
    int Experience { get; }

    /// <summary>
    /// Current level.
    /// </summary>
    int Level { get; }

    /// <summary>
    /// Called when the player logs in.
    /// </summary>
    void OnLogin(IMudContext ctx);

    /// <summary>
    /// Called when the player logs out.
    /// </summary>
    void OnLogout(IMudContext ctx);

    /// <summary>
    /// Award experience points to the player.
    /// </summary>
    void AwardExperience(int amount, IMudContext ctx);
}

/// <summary>A player who can tell how far it is to the next level.</summary>
public interface IHasLevelGoal : IPlayer
{
    /// <summary>The total experience at which the next level is reached.</summary>
    int NextLevelExperience { get; }
}
