using System.Globalization;
using System.Text.Json;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Players;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Network.Web;

/// <summary>
/// Register, log in, log out and who am I. The web has no rules of its own: who may log in is for
/// <see cref="PlayerAuthenticator"/> and who may be created for <see cref="PlayerRegistration"/>.
/// </summary>
public sealed class WebAuthEndpoints
{
    private const int MaxBodyBytes = 16 * 1024;

    private sealed record Credentials(string? Name, string? Password, bool RememberMe);

    private readonly WebSettings _settings;
    private readonly WebServices _services;
    private readonly WebSessionStore _sessions;
    private readonly bool _loopbackOnly;
    private readonly Action<string> _loggedOut;
    private readonly AuthHashGate _gate = new();

    public WebAuthEndpoints(WebSettings settings, WebServices services, WebSessionStore sessions, bool loopbackOnly, Action<string> loggedOut)
    {
        _settings = settings;
        _services = services;
        _sessions = sessions;
        _loopbackOnly = loopbackOnly;
        _loggedOut = loggedOut;
    }

    public void Map(IEndpointRouteBuilder routes)
    {
        routes.MapPost("/api/auth/login", (RequestDelegate)(context => Guarded(context, LoginAsync)));
        routes.MapPost("/api/auth/register", (RequestDelegate)(context => Guarded(context, RegisterAsync)));
        routes.MapPost("/api/auth/logout", (RequestDelegate)(context => Guarded(context, LogoutAsync)));
        routes.MapGet("/api/session", (RequestDelegate)SessionAsync);
        routes.MapGet("/api/commands", (RequestDelegate)CommandsAsync);
    }

    /// <summary>A request from a browser names the page it came from; only our own may change anything.</summary>
    public static bool IsAllowedOrigin(HttpRequest request, WebSettings settings)
    {
        var origin = request.Headers.Origin.ToString();
        if (origin.Length == 0)
            return false;

        return origin.Equals($"{request.Scheme}://{request.Host}", StringComparison.OrdinalIgnoreCase)
            || settings.AllowedOrigins.Any(o => o.TrimEnd('/').Equals(origin, StringComparison.OrdinalIgnoreCase));
    }

    public static string? RemoteAddress(HttpContext context)
    {
        var address = context.Connection.RemoteIpAddress;
        return address is { IsIPv4MappedToIPv6: true } ? address.MapToIPv4().ToString() : address?.ToString();
    }

    public WebLogin? CurrentLogin(HttpContext context) => _sessions.Find(context.Request.Cookies[CookieName(context)]);

    // A cookie without Secure only for a plain server that nothing outside the machine can reach
    private bool SecureCookie(HttpContext context) => context.Request.IsHttps || _settings.BehindProxy || !_loopbackOnly;

    private string CookieName(HttpContext context) => SecureCookie(context) ? "__Host-jitrealm" : "jitrealmsid";

    private Task Guarded(HttpContext context, Func<HttpContext, Task> handle)
    {
        if (!IsAllowedOrigin(context.Request, _settings))
            return ErrorAsync(context, StatusCodes.Status403Forbidden, "forbidden_origin");
        if (!context.Request.HasJsonContentType())
            return ErrorAsync(context, StatusCodes.Status400BadRequest, "invalid_request");

        return handle(context);
    }

    private async Task LoginAsync(HttpContext context)
    {
        if (await ReadCredentialsAsync(context) is not { } body)
            return;

        var (name, password) = (body.Name!, body.Password!);
        var remote = RemoteAddress(context);
        var authenticator = _services.Authenticator;
        if (authenticator.IsThrottled(remote))
        {
            await ThrottledAsync(context, "throttled", authenticator.RetryAfter(name, remote));
            return;
        }

        var (ran, result) = await _gate.TryRunAsync(() => authenticator.AuthenticateAsync(name, password, remote));
        if (!ran)
        {
            await ErrorAsync(context, StatusCodes.Status503ServiceUnavailable, "unavailable");
            return;
        }

        if (result != LoginResult.Success)
            Log.For("Web").LogInformation("Login refused for {Address}: {Result}", remote, result);

        switch (result)
        {
            case LoginResult.Success:
                if (await _services.Accounts.LoadPlayerDataAsync(name) is { } account)
                {
                    Log.For("Web").LogInformation("{Name} logged in from {Address}", account.Name, remote);
                    await LogInAsync(context, account, body.RememberMe, StatusCodes.Status200OK);
                }
                else
                {
                    await ErrorAsync(context, StatusCodes.Status503ServiceUnavailable, "unavailable");
                }
                return;
            case LoginResult.Banned:
                await ErrorAsync(context, StatusCodes.Status403Forbidden, "banned");
                return;
            case LoginResult.Throttled:
                await ThrottledAsync(context, "throttled", authenticator.RetryAfter(name, remote));
                return;
            default:
                await ErrorAsync(context, StatusCodes.Status401Unauthorized, "invalid_credentials");
                return;
        }
    }

    private async Task RegisterAsync(HttpContext context)
    {
        if (await ReadCredentialsAsync(context) is not { } body)
            return;

        var remote = RemoteAddress(context);
        var (ran, result) = await _gate.TryRunAsync(() => _services.Registration.RegisterAsync(body.Name!, body.Password!, remote));
        if (!ran)
        {
            await ErrorAsync(context, StatusCodes.Status503ServiceUnavailable, "unavailable");
            return;
        }

        switch (result!.Status)
        {
            case RegistrationStatus.Created:
                Log.For("Web").LogInformation("New player {Name} registered from {Address}", result.Account!.Name, remote);
                await LogInAsync(context, result.Account, body.RememberMe, StatusCodes.Status201Created);
                return;
            case RegistrationStatus.Blocked:
                Log.For("Web").LogWarning("Registration refused for {Address}", remote);
                await ThrottledAsync(context, "registration_blocked", _services.Authenticator.RegistrationRetryAfter(remote));
                return;
            case RegistrationStatus.Closed:
                await ErrorAsync(context, StatusCodes.Status403Forbidden, "registration_closed", "This server takes no new players.");
                return;
            case RegistrationStatus.NameTaken:
                await ErrorAsync(context, StatusCodes.Status409Conflict, "name_taken");
                return;
            default:
                await ErrorAsync(context, StatusCodes.Status400BadRequest,
                    result.Status == RegistrationStatus.InvalidName ? "invalid_name" : "invalid_password", result.Reason);
                return;
        }
    }

    private Task LogoutAsync(HttpContext context)
    {
        if (CurrentLogin(context) is { } login)
        {
            _sessions.Revoke(login.Key);
            _loggedOut(login.Key);
            Log.For("Web").LogInformation("{Name} logged out", login.PlayerName);
        }

        context.Response.Cookies.Delete(CookieName(context), Cookie(context, maxAge: null));
        context.Response.StatusCode = StatusCodes.Status204NoContent;
        return Task.CompletedTask;
    }

    // A changed password ends the sessions that were logged in with the old one
    private async Task<PlayerAccountData?> CurrentAccountAsync(HttpContext context) =>
        CurrentLogin(context) is { } login
        && await _services.Accounts.LoadPlayerDataAsync(login.PlayerName) is { } account
        && account.PasswordHash == login.PasswordStamp
            ? account
            : null;

    private async Task SessionAsync(HttpContext context)
    {
        if (await CurrentAccountAsync(context) is { } account)
            await context.Response.WriteAsJsonAsync(new { authenticated = true, name = account.Name, isWizard = account.IsWizard }, WebProtocol.Json);
        else
            await context.Response.WriteAsJsonAsync(new { authenticated = false }, WebProtocol.Json);
    }

    private async Task CommandsAsync(HttpContext context)
    {
        if (await CurrentAccountAsync(context) is not { } account)
        {
            await ErrorAsync(context, StatusCodes.Status401Unauthorized, "not_authenticated");
            return;
        }

        var commands = _services.Commands.GetAllCommands().Concat(_services.Commands.GetHelpOnlyCommands())
            .Where(c => account.IsWizard || !c.IsWizardOnly)
            .OrderBy(c => c.Name, StringComparer.Ordinal)
            .Select(c => new { name = c.Name, aliases = c.Aliases, usage = c.Usage, description = c.Description, category = c.Category, wizardOnly = c.IsWizardOnly });
        await context.Response.WriteAsJsonAsync(commands, WebProtocol.Json);
    }

    private Task LogInAsync(HttpContext context, PlayerAccountData account, bool rememberMe, int status)
    {
        var lifetime = rememberMe ? TimeSpan.FromDays(_settings.RememberMeDays) : TimeSpan.FromHours(_settings.SessionHours);
        var token = _sessions.Create(account.Name, account.PasswordHash, lifetime);

        // Without "remember me" the browser forgets the cookie when it closes
        context.Response.Cookies.Append(CookieName(context), token, Cookie(context, rememberMe ? lifetime : null));
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(new { name = account.Name, isWizard = account.IsWizard }, WebProtocol.Json);
    }

    private CookieOptions Cookie(HttpContext context, TimeSpan? maxAge) => new()
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Secure = SecureCookie(context),
        Path = "/",
        MaxAge = maxAge
    };

    // The name and password, or null once the request has been answered with what is wrong with it
    private static async Task<Credentials?> ReadCredentialsAsync(HttpContext context)
    {
        var buffer = new byte[MaxBodyBytes + 1];
        var length = 0;
        int read;
        while (length < buffer.Length && (read = await context.Request.Body.ReadAsync(buffer.AsMemory(length))) > 0)
            length += read;

        if (length > MaxBodyBytes)
        {
            await ErrorAsync(context, StatusCodes.Status413PayloadTooLarge, "invalid_request");
            return null;
        }

        Credentials? body = null;
        try
        {
            body = JsonSerializer.Deserialize<Credentials>(buffer.AsSpan(0, length), WebProtocol.Json);
        }
        catch (JsonException)
        {
            // Answered below
        }

        if (body?.Name is not { Length: > 0 and <= 64 } || body.Password is not { Length: > 0 and <= 256 })
        {
            await ErrorAsync(context, StatusCodes.Status400BadRequest, "invalid_request");
            return null;
        }

        return body with { Name = body.Name.Trim() };
    }

    private static Task ThrottledAsync(HttpContext context, string error, TimeSpan retryAfter)
    {
        var seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
        context.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        return context.Response.WriteAsJsonAsync(new { error, retryAfterSeconds = seconds }, WebProtocol.Json);
    }

    private static Task ErrorAsync(HttpContext context, int status, string error, string? reason = null)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(new { error, reason }, WebProtocol.Json);
    }
}
