using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Formatting;
using JitRealm.Mud.Network.Ssh;
using JitRealm.Mud.Players;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Network;

// Connections: telnet and SSH, and logging in. Players are created in the web client.
public sealed partial class GameServer
{
    private void StartSsh()
    {
        if (!_settings.Ssh.Enabled)
            return;

        // A server that was asked for SSH but cannot offer it should not start half-way.
        var hostKey = SshHostKey.LoadOrCreate(_settings.Ssh.HostKeyPath);
        _ssh = new SshListener(_settings.Ssh, hostKey, _authenticator, _settings.SiteUrl);
        _ssh.Start();

        Log.For("Ssh").LogInformation("SSH listening on {Address}:{Port}", _ssh.Address, _ssh.Port);
        Log.For("Ssh").LogInformation("SSH host key: {Fingerprint} ({Algorithm})", hostKey.Fingerprint, SshHostKey.Algorithm);
        if (System.Security.Cryptography.MLKem.IsSupported)
            Log.For("Ssh").LogInformation("SSH key exchange: post-quantum hybrid (mlkem768x25519-sha256) available.");
        else
            Log.For("Ssh").LogWarning("SSH key exchange: post-quantum hybrid NOT available on this system (ML-KEM needs OpenSSL 3.5 or newer on Linux); clients fall back to classical key exchange.");
    }

    /// <summary>
    /// A player who has logged in over SSH: authentication is already done, so go straight into the world.
    /// </summary>
    private async void OnSshLogin(SshLogin login)
    {
        var session = new TelnetSession(login.Transport, $"ssh-{Interlocked.Increment(ref _sshSessionCounter):D6}");
        Log.For("Server").LogInformation("[{SessionId}] Connected over SSH as {Player}", session.SessionId, login.PlayerName);

        try
        {
            session.TerminalSize = login.Transport.WindowSize;
            session.EnableLineEditMode();
            if (login.NeedsAddress)
            {
                _ = CloseUnlessLoggedInAsync(session);
                await AskForAddressAsync(session, login.PlayerName);
                return;
            }

            await CompleteLoginAsync(session, login.PlayerName);
        }
        catch (Exception ex)
        {
            Log.For("Server").LogError(ex, "[{SessionId}] SSH login error", session.SessionId);
            await session.CloseAsync();
        }
    }

    // A password is read without echo, also before login when the client does the echoing
    private static async Task<string?> ReadSecretAsync(TelnetSession session)
    {
        session.HideInput = true;
        try
        {
            return await session.ReadLineBlockingAsync();
        }
        finally
        {
            session.HideInput = false;

            // The client no longer shows the Enter key, so end the prompt's line ourselves
            if (!session.EchoesInput)
                await session.WriteLineAsync("");
        }
    }

    private async void OnClientConnected(TelnetSession session)
    {
        Log.For("Server").LogInformation("[{SessionId}] Connected", session.SessionId);

        try
        {
            _telnetConnections.RemoveAll(s => !s.IsConnected);
            var limit = _settings.Server.MaxConnections;
            if (limit > 0 && _telnetConnections.Count >= limit)
            {
                Log.For("Server").LogWarning("Refused {Address}: too many connections", session.RemoteAddress);
                await session.WriteLineAsync("Too many connections. Try again later.");
                await session.CloseAsync();
                return;
            }
            var perAddress = _settings.Server.MaxConnectionsPerAddress;
            if (perAddress > 0 && AddressCounter.Counts(session.RemoteAddress)
                && _telnetConnections.Count(s => s.RemoteAddress == session.RemoteAddress) >= perAddress)
            {
                Log.For("Server").LogWarning("Refused {Address}: too many connections from one address", session.RemoteAddress);
                await session.WriteLineAsync("Too many connections from your address. Try again later.");
                await session.CloseAsync();
                return;
            }
            _telnetConnections.Add(session);
            _ = CloseUnlessLoggedInAsync(session);

            // The server echoes from the start. Clients that do not echo locally (Windows telnet)
            // would otherwise show nothing at the login prompts, and passwords can be hidden.
            session.EnableLineEditMode();

            // Show centered welcome banner with ASCII art
            await WelcomeScreen.RenderAsync(
                session.WriteRawAsync,
                _settings.Server.Version,
                session.TerminalSize.Width,
                session.TerminalSize.Height,
                session.SupportsAnsi
            );

            await HandleLoginAsync(session);
        }
        catch (Exception ex)
        {
            Log.For("Server").LogError(ex, "[{SessionId}] Login error", session.SessionId);
            await session.CloseAsync();
        }
    }

    /// <summary>A connection that has not logged in after a while is closed, so it does not stay for ever.</summary>
    private async Task CloseUnlessLoggedInAsync(TelnetSession session)
    {
        var seconds = _settings.Server.LoginTimeoutSeconds;
        if (seconds <= 0)
            return;

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(seconds), _cancellationToken);
            if (session.PlayerId is not null || !session.IsConnected)
                return;

            Log.For("Server").LogInformation("[{SessionId}] Closing: login took too long", session.SessionId);
            await session.WriteLineAsync("");
            await session.WriteLineAsync("Login timed out.");
            await session.CloseAsync();
        }
        catch (OperationCanceledException)
        {
            // The server is stopping
        }
        catch (Exception ex)
        {
            Log.For("Server").LogError(ex, "[{SessionId}] Could not close a timed out login", session.SessionId);
        }
    }

    private async Task HandleLoginAsync(TelnetSession session)
    {
        await session.WriteLineAsync("");

        if (_authenticator.IsThrottled(session.RemoteAddress))
        {
            await session.WriteLineAsync("Too many failed logins from your address. Try again later.");
            await session.CloseAsync();
            return;
        }

        await session.WriteLineAsync($"New here? Create an account in the web client: {_settings.SiteUrl}");
        await session.WriteLineAsync("Log in with your email address. An older player without one uses the name.");

        const int maxAttempts = 3;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            await session.WriteAsync("Email address: ");
            var login = await session.ReadLineBlockingAsync();
            if (string.IsNullOrWhiteSpace(login))
            {
                await session.WriteLineAsync("Goodbye!");
                await session.CloseAsync();
                return;
            }

            await session.WriteAsync("Password: ");
            var password = await ReadSecretAsync(session);
            if (string.IsNullOrWhiteSpace(password))
            {
                await session.WriteLineAsync("Goodbye!");
                await session.CloseAsync();
                return;
            }

            var result = await _authenticator.AuthenticateAsync(login.Trim(), password, session.RemoteAddress);
            switch (result.Result)
            {
                case LoginResult.Success when result.NeedsAddress:
                    await AskForAddressAsync(session, result.PlayerName!);
                    return;
                case LoginResult.Success:
                    await CompleteLoginAsync(session, result.PlayerName!);
                    return;
                case LoginResult.Banned:
                    await session.WriteLineAsync("That player is banned. Disconnecting.");
                    await session.CloseAsync();
                    return;
                case LoginResult.Throttled:
                    await session.WriteLineAsync("Too many failed logins. Try again later.");
                    await session.CloseAsync();
                    return;
            }

            // Not which of the two: that would tell who plays here
            await session.WriteLineAsync("Wrong email address or password.");
        }

        await session.WriteLineAsync("Too many failed attempts. Disconnecting.");
        await session.CloseAsync();
    }

    /// <summary>
    /// A player from before email addresses, who has logged in with the name: nothing more happens until
    /// they have given an address and used the link that is mailed to it.
    /// </summary>
    private async Task AskForAddressAsync(TelnetSession session, string playerName)
    {
        await session.WriteLineAsync("Your player needs an email address. You log in with it from now on, and can get a new password if you forget yours.");

        const int maxAttempts = 3;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            await session.WriteAsync("Your email address: ");
            var address = await session.ReadLineBlockingAsync();
            if (string.IsNullOrWhiteSpace(address))
                break;

            var request = await _emails.AskForAddressAsync(playerName, address, session.RemoteAddress);
            if (request.Status == EmailRequestStatus.InvalidEmail)
            {
                await session.WriteLineAsync("That is not an email address.");
                continue;
            }

            await session.WriteLineAsync(request.Status switch
            {
                EmailRequestStatus.Sent => "Check your email and open the link in it. Then log in with your email address.",
                EmailRequestStatus.TooMany => "Too much mail has been asked for today. Try again tomorrow.",
                _ => "This server cannot send mail right now. Try again later."
            });
            break;
        }

        await session.WriteLineAsync("Goodbye!");
        await session.CloseAsync();
    }

    /// <summary>
    /// Put an authenticated player into the world, whichever way they connected.
    /// </summary>
    private async Task CompleteLoginAsync(ISession session, string name)
    {
        // Mark as logged in before anything is awaited, so that two logins cannot both get through
        if (!_loggedInPlayers.Add(name))
        {
            await session.WriteLineAsync("That player is already logged in. Disconnecting.");
            await session.CloseAsync();
            return;
        }

        PlayerAccountData? accountData = null;
        var ready = false;
        try
        {
            // Load player data
            accountData = await _accounts.LoadPlayerDataAsync(name);

            // Update last login time
            if (accountData is not null)
                await _accounts.UpdateLastLoginAsync(name);
            ready = accountData is not null;
        }
        finally
        {
            // Or the name would count as logged in until the server is restarted
            if (!ready)
                _loggedInPlayers.Remove(name);
        }

        if (accountData is null)
        {
            await session.WriteLineAsync("Error loading player data. Disconnecting.");
            await session.CloseAsync();
            return;
        }

        // Create player in world
        await SetupPlayerInWorldAsync(session, accountData);
    }
}
