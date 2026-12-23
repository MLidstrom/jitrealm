using System.Text.Json;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Network.Web;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Network;

// Browsers: putting them into the world and telling them what is around them.
public sealed partial class GameServer
{
    private const int StateIntervalMs = 250;

    private WebGateway? _web;

    /// <summary>The port of the web server, once it is running; 0 before that and without one.</summary>
    public int WebPort => _web?.Port ?? 0;

    private WebGateway CreateWebGateway() => new(_settings.Web, _settings.Server.Version,
        new WebServices(_accounts, _authenticator, _registration, _commandRegistry));

    private void AcceptWebLogins()
    {
        if (_web is null)
            return;

        foreach (var session in _web.TakePendingLogins())
            OnWebLogin(_web, session);
    }

    /// <summary>A browser whose cookie has been checked. What may have changed since it logged in is checked here.</summary>
    private async void OnWebLogin(WebGateway web, WebSession session)
    {
        try
        {
            var login = session.Login;
            var account = await _accounts.LoadPlayerDataAsync(login.PlayerName);
            if (!session.IsConnected)
                return;

            if (account is null || account.PasswordHash != login.PasswordStamp)
            {
                web.Sessions.Revoke(login.Key);
                session.Close(WebProtocol.CloseNotAuthenticated, "Log in again.");
                return;
            }

            if (_state.BanManager?.IsBanned(account.Name) == true)
            {
                web.Sessions.Revoke(login.Key);
                session.Close(WebProtocol.CloseForbidden, "That player is banned.");
                return;
            }

            if (_loggedInPlayers.Contains(account.Name))
            {
                switch (_state.Sessions.GetByPlayerName(account.Name))
                {
                    // The newest browser takes over: the old connection may be one whose network is
                    // gone without the server having noticed, and would otherwise lock the player out
                    case WebSession { IsConnected: true } old:
                        old.Close(WebProtocol.CloseForbidden, "This account was opened in another tab or device.");
                        web.Requeue(session);
                        break;

                    // A reloaded page can be here before the old connection has been logged out
                    case { IsConnected: false }:
                        web.Requeue(session);
                        break;

                    default:
                        session.Close(WebProtocol.CloseForbidden, "This account is open in another tab or device.");
                        break;
                }

                return;
            }

            session.Send(new AuthMessage(account.Name, account.IsWizard, WebFeatures));
            // Claims the name before it awaits anything
            await CompleteLoginAsync(session, account.Name);
        }
        catch (Exception ex)
        {
            Log.For("Web").LogError(ex, "[{SessionId}] Login error", session.SessionId);
            await session.CloseAsync();
        }
    }

    private static readonly string[] WebFeatures = ["state", "map"];

    /// <summary>Send each browser its surroundings when they have changed, at most four times a second.</summary>
    private void PublishWebState()
    {
        if (_web is null)
            return;

        var now = Environment.TickCount64;
        foreach (var session in _state.Sessions.GetAll())
        {
            if (session is not WebSession { IsConnected: true, PlayerId: not null } web || now < web.NextStateAt)
                continue;
            web.NextStateAt = now + StateIntervalMs;

            try
            {
                var json = JsonSerializer.Serialize(WebStateBuilder.Build(_state, web), WebProtocol.Json);
                if (json == web.LastState)
                    continue;

                web.LastState = json;
                using var document = JsonDocument.Parse(json);
                web.Send(new StateMessage(++web.StateRevision, document.RootElement.Clone()));
            }
            catch (Exception ex)
            {
                // World code can fail; the others and the game go on
                Log.For("Web").LogError(ex, "[{SessionId}] Could not build the state", web.SessionId);
                web.NextStateAt = now + 10_000;
            }
        }
    }
}
