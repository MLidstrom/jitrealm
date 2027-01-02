using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using JitRealm.Mud.Network.Web;
using JitRealm.Mud.Players;
using Xunit;

namespace JitRealm.Tests;

// Accounts with an email address, the way the pages of the web client use them.
public sealed partial class WebServerTests
{
    private const string Tester = "tester@example.com";

    private TestEmails Emails => new(Outbox);

    private PlayerAccountService Accounts => new(_settings);

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<string?> ErrorAsync(HttpResponseMessage response) =>
        (await JsonAsync(response)).GetProperty("error").GetString();

    [Fact]
    public async Task ANewPlayerExistsOnceTheLinkInTheMailIsUsed()
    {
        using var browser = Browser();

        var asked = await browser.PostAsync("/api/auth/register", "Tester");

        Assert.Equal(HttpStatusCode.Accepted, asked.StatusCode);
        Assert.False(await Accounts.PlayerExistsAsync("Tester"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.PostAsync("/api/auth/login", "Tester")).StatusCode);

        var token = await Emails.TokenAsync(Tester, "confirm");
        var link = await JsonAsync(await browser.Http.PostAsJsonAsync("/api/auth/link", new { token }));
        Assert.Equal("register", link.GetProperty("kind").GetString());
        Assert.Equal("Tester", link.GetProperty("name").GetString());
        // Looking is not confirming: a mail program may open the page
        Assert.False(await Accounts.PlayerExistsAsync("Tester"));

        Assert.Equal(HttpStatusCode.OK, (await browser.Http.PostAsJsonAsync("/api/auth/confirm", new { token })).StatusCode);
        using var socket = await browser.ConnectAsync();
        await socket.ExpectAsync("state");

        // Once only, and from then on with the address in any case
        Assert.Equal(HttpStatusCode.Gone, (await browser.Http.PostAsJsonAsync("/api/auth/confirm", new { token })).StatusCode);
        using var other = Browser();
        Assert.Equal(HttpStatusCode.OK, (await other.Http.PostAsJsonAsync("/api/auth/login", new { email = " TESTER@Example.com ", password = Password })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.Http.PostAsJsonAsync("/api/auth/login", new { email = "Tester", password = Password })).StatusCode);
    }

    [Fact]
    public async Task AnAddressThatHasAPlayerIsToldSoInTheMailOnly()
    {
        using var browser = Browser();
        await browser.RegisterAsync("Tester");

        var known = await browser.Http.PostAsJsonAsync("/api/auth/register", new { email = Tester, name = "Second", password = Password });
        Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
        Assert.Equal(43, (await JsonAsync(known)).GetProperty("id").GetString()!.Length);

        var mail = await Emails.ExpectAsync(Tester, 2);
        Assert.Contains("already", mail);
        Assert.DoesNotContain("#", mail);

        // The name is kept as for anyone else, or asking for it again would tell
        var again = await browser.Http.PostAsJsonAsync("/api/auth/register", new { email = "other@example.com", name = "Second", password = Password });
        Assert.Equal("name_taken", await ErrorAsync(again));
    }

    [Fact]
    public async Task RegistrationHasRules()
    {
        using var browser = Browser();
        async Task<HttpResponseMessage> Ask(string email, string name, string password = Password) =>
            await browser.Http.PostAsJsonAsync("/api/auth/register", new { email, name, password });

        Assert.Equal("invalid_password", await ErrorAsync(await Ask(Tester, "Tester", "short")));
        Assert.Equal("invalid_name", await ErrorAsync(await Ask(Tester, "new")));
        Assert.Equal("invalid_name", await ErrorAsync(await Ask(Tester, "Lily")));
        Assert.Equal("invalid_email", await ErrorAsync(await Ask("tester", "Tester")));
        await Ask(Tester, "Tester");
        Assert.Equal(HttpStatusCode.Conflict, (await Ask("other@example.com", "tester")).StatusCode);

        await Ask("second@example.com", "Second");
        await Ask("third@example.com", "Third");
        var fourth = await Ask("fourth@example.com", "Fourth");

        Assert.Equal(HttpStatusCode.TooManyRequests, fourth.StatusCode);
        Assert.Equal("registration_blocked", await ErrorAsync(fourth));
    }

    [Fact]
    public async Task TheMailCanBeSentAgainWithANewLink()
    {
        using var browser = Browser();
        var id = (await JsonAsync(await browser.PostAsync("/api/auth/register", "Tester"))).GetProperty("id").GetString();
        var first = await Emails.TokenAsync(Tester, "confirm");

        Assert.Equal(HttpStatusCode.Accepted, (await browser.Http.PostAsJsonAsync("/api/auth/resend", new { id })).StatusCode);
        var second = await Emails.TokenAsync(Tester, "confirm", 2);

        Assert.Equal(HttpStatusCode.Gone, (await browser.Http.PostAsJsonAsync("/api/auth/confirm", new { token = first })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.Http.PostAsJsonAsync("/api/auth/confirm", new { token = second })).StatusCode);
    }

    [Fact]
    public async Task AnAddressGetsFiveMailsADay()
    {
        using var browser = Browser();
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Accepted, (await browser.Http.PostAsJsonAsync("/api/auth/forgot", new { email = Tester })).StatusCode);

        var sixth = await browser.Http.PostAsJsonAsync("/api/auth/forgot", new { email = Tester });

        Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
        Assert.Equal("too_many_emails", await ErrorAsync(sixth));
        Assert.Empty(Emails.To(Tester));
    }

    [Fact]
    public async Task ANewPasswordLogsEveryoneElseOut()
    {
        using var thief = Browser();
        await thief.RegisterAsync("Tester");
        using var open = await thief.ConnectAsync();
        await open.ExpectAsync("state");

        using var owner = Browser();
        await owner.Http.PostAsJsonAsync("/api/auth/forgot", new { email = Tester });
        var token = await Emails.TokenAsync(Tester, "reset", 2);
        // A link for a password confirms nothing
        Assert.Equal(HttpStatusCode.Gone, (await owner.Http.PostAsJsonAsync("/api/auth/confirm", new { token })).StatusCode);
        Assert.Equal("invalid_password", await ErrorAsync(await owner.Http.PostAsJsonAsync("/api/auth/reset", new { token, password = "short" })));

        var reset = await owner.Http.PostAsJsonAsync("/api/auth/reset", new { token, password = "another-pw" });

        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        Assert.Equal(WebProtocol.CloseNotAuthenticated, await open.ExpectCloseAsync());
        Assert.False((await thief.Http.GetFromJsonAsync<JsonElement>("/api/session")).GetProperty("authenticated").GetBoolean());
        using var socket = await owner.ConnectAsync();
        await socket.ExpectAsync("state");
        Assert.Equal(HttpStatusCode.Gone, (await owner.Http.PostAsJsonAsync("/api/auth/reset", new { token, password = "third-time" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await thief.PostAsync("/api/auth/login", "Tester")).StatusCode);
        Assert.Contains("was changed", await Emails.ExpectAsync(Tester, 3));
    }

    [Fact]
    public async Task AnOlderPlayerGivesAnAddressBeforePlaying()
    {
        await Accounts.CreateAccountAsync("Tester", Password);
        using var browser = Browser();

        var login = await browser.Http.PostAsJsonAsync("/api/auth/login", new { email = "tester", password = Password });
        Assert.True((await JsonAsync(login)).GetProperty("needsEmail").GetBoolean());
        Assert.False((await browser.Http.GetFromJsonAsync<JsonElement>("/api/session")).GetProperty("authenticated").GetBoolean());

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await browser.Http.PostAsJsonAsync("/api/account/email", new { name = "Tester", email = Tester, password = "wrong-password" })).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted,
            (await browser.Http.PostAsJsonAsync("/api/account/email", new { name = "Tester", email = Tester, password = Password })).StatusCode);
        var token = await Emails.TokenAsync(Tester, "confirm");

        // Whoever got a mail meant for someone else does not get the player
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.Http.PostAsJsonAsync("/api/auth/confirm", new { token })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.Http.PostAsJsonAsync("/api/auth/confirm", new { token, password = "wrong-password" })).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await browser.Http.PostAsJsonAsync("/api/auth/confirm", new { token, password = Password })).StatusCode);
        using var socket = await browser.ConnectAsync();
        await socket.ExpectAsync("state");
        // The name has been used for the last time
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.Http.PostAsJsonAsync("/api/auth/login", new { email = "tester", password = Password })).StatusCode);
    }

    [Fact]
    public async Task AChangedAddressIsConfirmedAndTheOldOneTold()
    {
        const string changed = "changed@example.com";
        using var browser = Browser();
        await browser.RegisterAsync("Tester");

        Assert.Equal(HttpStatusCode.Accepted, (await browser.Http.PostAsJsonAsync("/api/account/email", new { email = changed, password = Password })).StatusCode);
        var token = await Emails.TokenAsync(changed, "confirm");
        Assert.Equal(Tester, (await browser.Http.GetFromJsonAsync<JsonElement>("/api/account")).GetProperty("email").GetString());

        await browser.Http.PostAsJsonAsync("/api/auth/confirm", new { token, password = Password });

        Assert.Equal(changed, (await browser.Http.GetFromJsonAsync<JsonElement>("/api/account")).GetProperty("email").GetString());
        Assert.Contains("now uses another email address", await Emails.ExpectAsync(Tester, 2));
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.PostAsync("/api/auth/login", "Tester")).StatusCode);
        Assert.Null(await Accounts.FindByEmailAsync(Tester));
    }

    [Fact]
    public async Task ADeletedAccountIsGone()
    {
        using var browser = Browser();
        await browser.RegisterAsync("Tester");
        using var socket = await browser.ConnectAsync();
        await socket.ExpectAsync("state");

        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.Http.PostAsJsonAsync("/api/account/delete", new { password = "wrong-password" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await browser.Http.PostAsJsonAsync("/api/account/delete", new { password = Password })).StatusCode);

        Assert.Equal(WebProtocol.CloseNotAuthenticated, await socket.ExpectCloseAsync());
        Assert.False(await Accounts.PlayerExistsAsync("Tester"));
        Assert.False(Directory.Exists(Accounts.GetPlayerDirectory("Tester")));
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.PostAsync("/api/auth/login", "Tester")).StatusCode);

        // The name and the address are free again
        Assert.Equal(HttpStatusCode.Accepted, (await browser.PostAsync("/api/auth/register", "Tester")).StatusCode);
        Assert.NotEmpty(await Emails.TokenAsync(Tester, "confirm", 2));
    }

    [Fact]
    public async Task AWizardIsNotDeletedHere()
    {
        using var browser = Browser();
        await browser.RegisterAsync("Tester");
        await Accounts.UpdateAsync("Tester", a => a.IsWizard = true);

        Assert.Equal("wizard_account", await ErrorAsync(await browser.Http.PostAsJsonAsync("/api/account/delete", new { password = Password })));
        Assert.True(await Accounts.PlayerExistsAsync("Tester"));
    }
}
