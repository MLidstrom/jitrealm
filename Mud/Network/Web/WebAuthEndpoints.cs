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
/// Everything about accounts: create one, log in and out, a forgotten password, a new address, delete it.
/// The web has no rules of its own: who may log in is for <see cref="PlayerAuthenticator"/>, who may be
/// created for <see cref="PlayerRegistration"/>, and the links in the mail for <see cref="AccountEmails"/>.
/// An email address is never logged, and told only to its owner.
/// </summary>
public sealed class WebAuthEndpoints
{
    private const int MaxBodyBytes = 16 * 1024;

    /// <summary>What a request may hold. Each kind uses some of it; see <see cref="ReadAsync"/>.</summary>
    private sealed record Body(string? Email, string? Name, string? Password, string? Token, string? Id, bool RememberMe);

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
        routes.MapPost("/api/auth/resend", (RequestDelegate)(context => Guarded(context, ResendAsync)));
        routes.MapPost("/api/auth/link", (RequestDelegate)(context => Guarded(context, DescribeLinkAsync)));
        routes.MapPost("/api/auth/confirm", (RequestDelegate)(context => Guarded(context, ConfirmAsync)));
        routes.MapPost("/api/auth/forgot", (RequestDelegate)(context => Guarded(context, ForgotAsync)));
        routes.MapPost("/api/auth/reset", (RequestDelegate)(context => Guarded(context, ResetAsync)));
        routes.MapPost("/api/auth/logout", (RequestDelegate)(context => Guarded(context, LogoutAsync)));
        routes.MapPost("/api/account/email", (RequestDelegate)(context => Guarded(context, ChangeEmailAsync)));
        routes.MapPost("/api/account/delete", (RequestDelegate)(context => Guarded(context, DeleteAsync)));
        routes.MapGet("/api/account", (RequestDelegate)AccountAsync);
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
        if (await ReadAsync(context, b => b.Email is not null && b.Password is not null) is not { } body
            || await CheckPasswordAsync(context, body.Email!, body.Password!) is not { } login)
            return;

        // Without an address nobody plays any more; the page asks for one, with the same password
        if (login.NeedsAddress)
        {
            await context.Response.WriteAsJsonAsync(new { needsEmail = true, name = login.PlayerName }, WebProtocol.Json);
            return;
        }

        if (await _services.Accounts.LoadPlayerDataAsync(login.PlayerName!) is not { } account)
        {
            await ErrorAsync(context, StatusCodes.Status503ServiceUnavailable, "unavailable");
            return;
        }

        Log.For("Web").LogInformation("{Name} logged in from {Address}", account.Name, RemoteAddress(context));
        await LogInAsync(context, account, body.RememberMe, StatusCodes.Status200OK);
    }

    // Who it is, or null once the request has been answered with why not
    private async Task<LoginAttempt?> CheckPasswordAsync(HttpContext context, string login, string password)
    {
        var remote = RemoteAddress(context);
        var authenticator = _services.Authenticator;
        if (authenticator.IsThrottled(remote))
        {
            await ThrottledAsync(context, "throttled", authenticator.RetryAfter(login, remote));
            return null;
        }

        var (ran, attempt) = await _gate.TryRunAsync(() => authenticator.AuthenticateAsync(login, password, remote));
        if (!ran)
        {
            await ErrorAsync(context, StatusCodes.Status503ServiceUnavailable, "unavailable");
            return null;
        }

        if (attempt!.Result == LoginResult.Success)
            return attempt;

        Log.For("Web").LogInformation("Login refused for {Address}: {Result}", remote, attempt.Result);
        await (attempt.Result switch
        {
            LoginResult.Banned => ErrorAsync(context, StatusCodes.Status403Forbidden, "banned"),
            LoginResult.Throttled => ThrottledAsync(context, "throttled", authenticator.RetryAfter(login, remote)),
            _ => ErrorAsync(context, StatusCodes.Status401Unauthorized, "invalid_credentials")
        });
        return null;
    }

    private async Task RegisterAsync(HttpContext context)
    {
        if (await ReadAsync(context, b => b.Email is not null && b.Name is not null && b.Password is not null) is not { } body)
            return;

        var remote = RemoteAddress(context);
        var (ran, result) = await _gate.TryRunAsync(() => _services.Registration.RegisterAsync(body.Email!, body.Name!, body.Password!, remote));
        if (!ran)
        {
            await ErrorAsync(context, StatusCodes.Status503ServiceUnavailable, "unavailable");
            return;
        }

        switch (result!.Status)
        {
            case RegistrationStatus.Sent:
                Log.For("Web").LogInformation("{Address} asked for the new player {Name}", remote, body.Name);
                context.Response.StatusCode = StatusCodes.Status202Accepted;
                await context.Response.WriteAsJsonAsync(new { sent = true, id = result.Id }, WebProtocol.Json);
                return;
            case RegistrationStatus.Blocked:
                Log.For("Web").LogWarning("Registration refused for {Address}", remote);
                await ThrottledAsync(context, "registration_blocked", _services.Authenticator.RegistrationRetryAfter(remote));
                return;
            case RegistrationStatus.TooManyEmails:
                await ThrottledAsync(context, "too_many_emails", result.RetryAfter);
                return;
            case RegistrationStatus.Closed:
                await ErrorAsync(context, StatusCodes.Status403Forbidden, "registration_closed");
                return;
            case RegistrationStatus.Unavailable:
                await ErrorAsync(context, StatusCodes.Status503ServiceUnavailable, "email_unavailable");
                return;
            case RegistrationStatus.NameTaken:
                await ErrorAsync(context, StatusCodes.Status409Conflict, "name_taken");
                return;
            case RegistrationStatus.InvalidEmail:
                await ErrorAsync(context, StatusCodes.Status400BadRequest, "invalid_email");
                return;
            default:
                await ErrorAsync(context, StatusCodes.Status400BadRequest,
                    result.Status == RegistrationStatus.InvalidName ? "invalid_name" : "invalid_password", result.Reason);
                return;
        }
    }

    private async Task ResendAsync(HttpContext context)
    {
        if (await ReadAsync(context, b => b.Id is not null) is { } body)
            await AnswerAsync(context, await _services.Registration.ResendAsync(body.Id!, RemoteAddress(context)));
    }

    private async Task ForgotAsync(HttpContext context)
    {
        if (await ReadAsync(context, b => b.Email is not null) is { } body)
            await AnswerAsync(context, _services.Emails.ForgotPassword(body.Email!, RemoteAddress(context)));
    }

    private static Task AnswerAsync(HttpContext context, EmailRequest request)
    {
        switch (request.Status)
        {
            case EmailRequestStatus.Sent:
                context.Response.StatusCode = StatusCodes.Status202Accepted;
                return context.Response.WriteAsJsonAsync(new { sent = true }, WebProtocol.Json);
            case EmailRequestStatus.InvalidEmail:
                return ErrorAsync(context, StatusCodes.Status400BadRequest, "invalid_email");
            case EmailRequestStatus.TooMany:
                return ThrottledAsync(context, "too_many_emails", request.RetryAfter);
            default:
                return ErrorAsync(context, StatusCodes.Status503ServiceUnavailable, "email_unavailable");
        }
    }

    private static Task InvalidLinkAsync(HttpContext context) => ErrorAsync(context, StatusCodes.Status410Gone, "invalid_link");

    /// <summary>What a link is for, so that the page can say so before anything happens.</summary>
    private async Task DescribeLinkAsync(HttpContext context)
    {
        if (await ReadAsync(context, b => b.Token is not null) is not { } body)
            return;

        if (_services.Emails.Find(body.Token!) is { } ticket)
            await context.Response.WriteAsJsonAsync(new { kind = ticket.Kind.ToString().ToLowerInvariant(), name = ticket.PlayerName }, WebProtocol.Json);
        else
            await InvalidLinkAsync(context);
    }

    private async Task ConfirmAsync(HttpContext context)
    {
        if (await ReadAsync(context, b => b.Token is not null) is not { } body)
            return;

        var ticket = _services.Emails.Find(body.Token!);
        PlayerAccountData? account = null;
        if (ticket?.Kind == TicketKind.Register)
        {
            account = await _services.Registration.ConfirmAsync(body.Token!);
            if (account is not null)
                Log.For("Web").LogInformation("New player {Name} registered from {Address}", account.Name, RemoteAddress(context));
        }
        else if (ticket?.Kind == TicketKind.Address)
        {
            if (body.Password is null)
            {
                await ErrorAsync(context, StatusCodes.Status400BadRequest, "invalid_request");
                return;
            }
            if (await _services.Accounts.LoadPlayerDataAsync(ticket.PlayerName) is { } owner)
            {
                if (await CheckPasswordAsync(context, owner.Email ?? owner.Name, body.Password) is null)
                    return;
                account = await _services.Emails.ConfirmAddressAsync(body.Token!);
                if (account is not null)
                    Log.For("Web").LogInformation("{Name} has confirmed an email address", account.Name);
            }
        }

        if (account is null)
            await InvalidLinkAsync(context);
        else
            await LogInAsync(context, account, body.RememberMe, StatusCodes.Status200OK);
    }

    private async Task ResetAsync(HttpContext context)
    {
        if (await ReadAsync(context, b => b.Token is not null && b.Password is not null) is not { } body)
            return;

        if (PlayerAccountService.ValidatePassword(body.Password!) is { } reason)
        {
            await ErrorAsync(context, StatusCodes.Status400BadRequest, "invalid_password", reason);
            return;
        }

        var (ran, account) = await _gate.TryRunAsync(() => _services.Emails.ResetPasswordAsync(body.Token!, body.Password!));
        if (!ran)
        {
            await ErrorAsync(context, StatusCodes.Status503ServiceUnavailable, "unavailable");
            return;
        }
        if (account is null)
        {
            await InvalidLinkAsync(context);
            return;
        }

        // Whoever was in with the old password is out, also of the world
        _sessions.RevokeAll(account.Name);
        await _services.EndSession(account.Name, false);
        Log.For("Web").LogInformation("{Name} has chosen a new password", account.Name);
        await LogInAsync(context, account, body.RememberMe, StatusCodes.Status200OK);
    }

    /// <summary>
    /// Ask for another address, or for the first one of an older account: then there is no login yet, and
    /// the request says who it is.
    /// </summary>
    private async Task ChangeEmailAsync(HttpContext context)
    {
        if (await ReadAsync(context, b => b.Email is not null && b.Password is not null) is not { } body)
            return;

        var login = body.Name ?? (await CurrentAccountAsync(context) is { } current ? current.Email ?? current.Name : null);
        if (login is null)
        {
            await ErrorAsync(context, StatusCodes.Status401Unauthorized, "not_authenticated");
            return;
        }

        if (await CheckPasswordAsync(context, login, body.Password!) is { } attempt)
            await AnswerAsync(context, await _services.Emails.AskForAddressAsync(attempt.PlayerName!, body.Email!, RemoteAddress(context)));
    }

    private async Task DeleteAsync(HttpContext context)
    {
        if (await ReadAsync(context, b => b.Password is not null) is not { } body)
            return;
        if (await CurrentAccountAsync(context) is not { } account)
        {
            await ErrorAsync(context, StatusCodes.Status401Unauthorized, "not_authenticated");
            return;
        }
        if (await CheckPasswordAsync(context, account.Email ?? account.Name, body.Password!) is null)
            return;
        if (account.IsWizard)
        {
            // A wizard's folder holds work that is part of the world
            await ErrorAsync(context, StatusCodes.Status403Forbidden, "wizard_account");
            return;
        }

        _sessions.RevokeAll(account.Name);
        await _services.EndSession(account.Name, true);
        Log.For("Web").LogInformation("{Name} has deleted the account", account.Name);
        context.Response.Cookies.Delete(CookieName(context), Cookie(context, maxAge: null));
        context.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    private async Task AccountAsync(HttpContext context)
    {
        if (await CurrentAccountAsync(context) is { } account)
            await context.Response.WriteAsJsonAsync(new { name = account.Name, email = account.Email, isWizard = account.IsWizard }, WebProtocol.Json);
        else
            await ErrorAsync(context, StatusCodes.Status401Unauthorized, "not_authenticated");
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

    // What was sent, or null once the request has been answered with what is wrong with it
    private static async Task<Body?> ReadAsync(HttpContext context, Predicate<Body> complete)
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

        Body? body = null;
        try
        {
            body = JsonSerializer.Deserialize<Body>(buffer.AsSpan(0, length), WebProtocol.Json);
        }
        catch (JsonException)
        {
            // Answered below
        }

        body = body is null ? null : body with { Email = Trimmed(body.Email), Name = Trimmed(body.Name) };
        if (body is null || !complete(body) || !Fits(body.Email, 254) || !Fits(body.Name, 64) || !Fits(body.Password, 256)
            || !Fits(body.Token, 128) || !Fits(body.Id, 128))
        {
            await ErrorAsync(context, StatusCodes.Status400BadRequest, "invalid_request");
            return null;
        }

        return body;

        static string? Trimmed(string? text) => text?.Trim();
        static bool Fits(string? text, int longest) => text is null || text.Length > 0 && text.Length <= longest;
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
