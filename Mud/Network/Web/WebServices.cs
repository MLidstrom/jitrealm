using JitRealm.Mud.Commands;
using JitRealm.Mud.Players;

namespace JitRealm.Mud.Network.Web;

/// <summary>
/// What the web server needs of the game. All of it is safe to use from a request's thread; the world
/// is not here, because it belongs to the game loop.
/// </summary>
/// <param name="EndSession">Take a player out of the world, and delete the account when asked to. Done by the game loop; the task ends when it has.</param>
public sealed record WebServices(
    PlayerAccountService Accounts,
    PlayerAuthenticator Authenticator,
    PlayerRegistration Registration,
    AccountEmails Emails,
    CommandRegistry Commands,
    Func<string, bool, Task> EndSession);
