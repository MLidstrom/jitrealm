using JitRealm.Mud.Commands;
using JitRealm.Mud.Players;

namespace JitRealm.Mud.Network.Web;

/// <summary>
/// What the web server needs of the game. All of it is safe to use from a request's thread; the world
/// is not here, because it belongs to the game loop.
/// </summary>
public sealed record WebServices(
    PlayerAccountService Accounts,
    PlayerAuthenticator Authenticator,
    PlayerRegistration Registration,
    CommandRegistry Commands);
