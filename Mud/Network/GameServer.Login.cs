using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Formatting;
using JitRealm.Mud.Network.Ssh;
using JitRealm.Mud.Players;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Network;

// Connections: telnet and SSH, logging in and creating players.
public sealed partial class GameServer
{
    private void StartSsh()
    {
        if (!_settings.Ssh.Enabled)
            return;

        // A server that was asked for SSH but cannot offer it should not start half-way.
        var hostKey = SshHostKey.LoadOrCreate(_settings.Ssh.HostKeyPath);
        _ssh = new SshListener(_settings.Ssh, hostKey, _authenticator);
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
            if (login.IsRegistration)
            {
                await session.WriteLineAsync("Creating a new player. Use the name you want, then log in with it next time.");
                _ = CloseUnlessLoggedInAsync(session);
                await HandleCreatePlayerAsync(session);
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

            // Show login prompts below the banner
            await WelcomeScreen.RenderLoginPromptAsync(
                session.WriteAsync,
                session.WriteLineAsync,
                showCreateHint: !_accounts.AnyPlayersExist()
            );

            // Wait for choice (blocking read for login flow)
            var choice = await session.ReadLineBlockingAsync();
            if (choice is null)
            {
                await session.CloseAsync();
                return;
            }

            choice = choice.Trim().ToLowerInvariant();

            if (choice.StartsWith("c"))
            {
                await HandleCreatePlayerAsync(session);
            }
            else
            {
                await HandleLoginAsync(session);
            }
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

        const int maxAttempts = 3;

        // Get player name (retry instead of immediately disconnecting)
        string? name = null;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            await session.WriteAsync("Enter player name: ");
            name = await session.ReadLineBlockingAsync();
            if (string.IsNullOrWhiteSpace(name))
            {
                await session.WriteLineAsync("Goodbye!");
                await session.CloseAsync();
                return;
            }
            name = name.Trim();

            if (await _accounts.PlayerExistsAsync(name))
                break;

            name = null;
            await session.WriteLineAsync("Player not found. Try again.");
        }

        if (name is null)
        {
            await session.WriteLineAsync("Too many failed attempts. Disconnecting.");
            await session.CloseAsync();
            return;
        }

        // Check if already logged in
        if (_loggedInPlayers.Contains(name))
        {
            await session.WriteLineAsync("That player is already logged in. Disconnecting.");
            await session.CloseAsync();
            return;
        }

        // Get password (retry instead of immediately disconnecting)
        string? password = null;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            await session.WriteAsync("Enter password: ");
            password = await ReadSecretAsync(session);
            if (string.IsNullOrWhiteSpace(password))
            {
                await session.WriteLineAsync("Goodbye!");
                await session.CloseAsync();
                return;
            }

            var result = await _authenticator.AuthenticateAsync(name, password, session.RemoteAddress);
            if (result == LoginResult.Success)
                break;

            if (result == LoginResult.Banned)
            {
                await session.WriteLineAsync("That player is banned. Disconnecting.");
                await session.CloseAsync();
                return;
            }

            if (result == LoginResult.Throttled)
            {
                await session.WriteLineAsync("Too many failed logins. Try again later.");
                await session.CloseAsync();
                return;
            }

            password = null;
            await session.WriteLineAsync("Invalid password. Try again.");
        }

        if (password is null)
        {
            await session.WriteLineAsync("Too many failed attempts. Disconnecting.");
            await session.CloseAsync();
            return;
        }

        await CompleteLoginAsync(session, name);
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

    private async Task HandleCreatePlayerAsync(TelnetSession session)
    {
        await session.WriteLineAsync("");

        if (!_settings.Player.AllowRegistration)
        {
            await session.WriteLineAsync("This server takes no new players.");
            await session.CloseAsync();
            return;
        }

        if (_authenticator.IsRegistrationBlocked(session.RemoteAddress))
        {
            await RefuseRegistrationAsync(session);
            return;
        }

        const int maxAttempts = 3;

        // Get player name (retry instead of disconnecting on typos)
        string? name = null;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            await session.WriteAsync("Enter player name: ");
            name = await session.ReadLineBlockingAsync();
            if (string.IsNullOrWhiteSpace(name))
            {
                await session.WriteLineAsync("Goodbye!");
                await session.CloseAsync();
                return;
            }
            name = name.Trim();

            var nameError = PlayerAccountService.ValidateNewPlayerName(name, _settings.Server.ReservedNames);
            if (nameError is not null)
            {
                await session.WriteLineAsync(nameError);
                name = null;
                continue;
            }

            if (await _accounts.PlayerExistsAsync(name))
            {
                _authenticator.RecordTakenName(session.RemoteAddress);
                if (_authenticator.IsRegistrationBlocked(session.RemoteAddress))
                {
                    await RefuseRegistrationAsync(session);
                    return;
                }

                await session.WriteLineAsync("That name is already taken. Try again.");
                name = null;
                continue;
            }

            break;
        }

        if (name is null)
        {
            await session.WriteLineAsync("Too many failed attempts. Disconnecting.");
            await session.CloseAsync();
            return;
        }

        // Get password (retry instead of disconnecting)
        string? password = null;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            await session.WriteAsync("Enter password: ");
            password = await ReadSecretAsync(session);
            if (string.IsNullOrWhiteSpace(password))
            {
                await session.WriteLineAsync("Goodbye!");
                await session.CloseAsync();
                return;
            }

            var passwordError = PlayerAccountService.ValidatePassword(password);
            if (passwordError is not null)
            {
                await session.WriteLineAsync(passwordError);
                password = null;
                continue;
            }

            await session.WriteAsync("Confirm password: ");
            var confirm = await ReadSecretAsync(session);
            if (confirm != password)
            {
                await session.WriteLineAsync("Passwords don't match. Try again.");
                password = null;
                continue;
            }

            break;
        }

        if (password is null)
        {
            await session.WriteLineAsync("Too many failed attempts. Disconnecting.");
            await session.CloseAsync();
            return;
        }

        // Others may have registered while this one was typing: the registration checks again
        var created = await _registration.RegisterAsync(name, password, session.RemoteAddress);
        if (created.Status == RegistrationStatus.Blocked)
        {
            await RefuseRegistrationAsync(session);
            return;
        }
        if (created.Account is not { } accountData || !_loggedInPlayers.Add(name))
        {
            await session.WriteLineAsync("That name is already taken. Disconnecting.");
            await session.CloseAsync();
            return;
        }

        await session.WriteLineAsync("");
        await session.WriteLineAsync($"Welcome to the realm, {name}!");

        // Create player in world (new player, no saved state)
        await SetupPlayerInWorldAsync(session, accountData);
    }

    private static async Task RefuseRegistrationAsync(TelnetSession session)
    {
        Log.For("Server").LogWarning("[{SessionId}] Registration refused for {Address}", session.SessionId, session.RemoteAddress);
        await session.WriteLineAsync("Too many new players from your address. Try again later.");
        await session.CloseAsync();
    }
}
