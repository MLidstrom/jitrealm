using JitRealm.Mud;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Players;
using JitRealm.Mud.Social;
using Xunit;

namespace JitRealm.Tests;

/// <summary>Letters between players, also to those who are logged out.</summary>
public sealed class MailTests : IAsyncLifetime
{
    private readonly string _directory = Directory.CreateTempSubdirectory("jitrealm-mail-").FullName;
    private PlayerAccountService _accounts = null!;
    private MailService _mail = null!;
    private TestWorld _world = null!;
    private WorldState State => _world.State;

    public async Task InitializeAsync()
    {
        var settings = new DriverSettings();
        settings.Paths.PlayersDirectory = _directory;
        _accounts = new PlayerAccountService(settings);
        _mail = new MailService(_accounts);
        await _accounts.CreateAccountAsync("Alice", "secret-password-1");
        await _accounts.CreateAccountAsync("Bob", "secret-password-2");

        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
        _world.Write("Rooms/post.cs", """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Post : IndoorRoomBase, IPostOffice
            {
                protected override string GetDefaultName() => "The Post";
                protected override string GetDefaultDescription() => "A post office.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>();
            }
            """);
        State.Mail = _mail;
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        Directory.Delete(_directory, recursive: true);
        return Task.CompletedTask;
    }

    private async Task<string> PlayerAsync(string name, string room = "Rooms/post.cs", bool wizard = false)
    {
        var id = await _world.SpawnAsync("std/player.cs", room);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, State.CreateContext(id));
        _world.AddSession(id, name, wizard);
        await State.Objects.LoadAsync<IRoom>(room, State);
        return id;
    }

    [Fact]
    public async Task ALetterReachesAPlayerWhoIsNotLoggedIn()
    {
        var result = await _mail.SendAsync("Alice", "bob", "Meet me at the inn.");

        Assert.Equal(MailSendResult.Sent, result);
        Assert.Equal(1, await _mail.UnreadAsync("Bob"));
        var letter = await _mail.ReadAsync("Bob", 1);
        Assert.Equal("Alice", letter!.From);
        Assert.Equal("Meet me at the inn.", letter.Text);
        Assert.Equal(0, await _mail.UnreadAsync("Bob"));
    }

    [Fact]
    public async Task ALetterToNobodyIsRefused()
    {
        Assert.Equal(MailSendResult.NoSuchPlayer, await _mail.SendAsync("Alice", "Nobody", "Hello"));
        Assert.Equal(MailSendResult.EmptyText, await _mail.SendAsync("Alice", "Bob", "  \u001b "));
    }

    [Fact]
    public async Task ALetterCanBeDeletedAndTheRestKeepTheirOrder()
    {
        await _accounts.UpdateAsync("Bob", a =>
        {
            a.Mail.Add(new MailMessage { From = "A", Text = "one" });
            a.Mail.Add(new MailMessage { From = "B", Text = "two" });
            a.Mail.Add(new MailMessage { From = "C", Text = "three" });
        });

        Assert.True(await _mail.DeleteAsync("Bob", 2));
        Assert.False(await _mail.DeleteAsync("Bob", 5));

        var left = await _mail.InboxAsync("Bob");
        Assert.Equal(new[] { "one", "three" }, left.Select(m => m.Text));
    }

    [Fact]
    public async Task AFullMailboxTakesNoMoreLetters()
    {
        await _accounts.UpdateAsync("Bob", a =>
        {
            for (var i = 0; i < MailService.MaxLetters; i++)
                a.Mail.Add(new MailMessage { From = "x", Text = "t" });
        });

        Assert.Equal(MailSendResult.MailboxFull, await _mail.SendAsync("Alice", "Bob", "one more"));
    }

    [Fact]
    public async Task ASecondLetterRightAfterIsRefused()
    {
        await _mail.SendAsync("Alice", "Bob", "first");

        Assert.Equal(MailSendResult.TooSoon, await _mail.SendAsync("Alice", "Bob", "second"));
    }

    [Fact]
    public async Task AnIgnoredSenderSeesSuccessButNothingIsKept()
    {
        await _accounts.UpdateAsync("Bob", a => a.State[IgnoreList.Key] = System.Text.Json.JsonSerializer.SerializeToElement(new[] { "alice" }));

        Assert.Equal(MailSendResult.Sent, await _mail.SendAsync("Alice", "Bob", "hello?"));
        Assert.Empty(await _mail.InboxAsync("Bob"));

        // but a wizard cannot be shut out
        Assert.Equal(MailSendResult.Sent, await _mail.SendAsync("Wanda", "Bob", "A word from the wizards.", senderIsWizard: true));
        Assert.Single(await _mail.InboxAsync("Bob"));
    }

    private async Task<List<string>> MailAsync(string playerId, string input)
    {
        var output = new List<string>();
        var args = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        await MailActions.RunAsync(State, playerId, args, output.Add);
        return output;
    }

    [Fact]
    public async Task ThePostOfficeSendsListsAndReadsLetters()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");

        await MailAsync(alice, "send bob Meet me at the inn");
        var list = await MailAsync(bob, "");
        Assert.Contains(list, line => line.Contains("[new]") && line.Contains("Alice"));

        var read = await MailAsync(bob, "read 1");
        Assert.Contains(read, line => line.Contains("Meet me at the inn"));
    }

    [Fact]
    public async Task AnOnlineRecipientIsToldAtOnce()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");

        await MailAsync(alice, "Bob hello there");

        var notice = State.Messages.Drain().Single(m => m.Type == MessageType.Notice);
        Assert.Equal(bob, notice.ToId);
        Assert.Contains("Alice", notice.Content);
        Assert.Contains("post office", notice.Content);
    }

    [Fact]
    public async Task MailIsALocalCommandOfThePostOfficeOnly()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob", room: TestWorld.Hub);
        var dispatcher = new LocalCommandDispatcher(State);

        Assert.Contains(dispatcher.GetAvailableCommands(alice), c => c.Command.Name == "mail");
        Assert.DoesNotContain(dispatcher.GetAvailableCommands(bob), c => c.Command.Name == "mail");

        Assert.True(await dispatcher.TryExecuteAsync(alice, "mail", new[] { "send", "bob", "hi" }, id => State.CreateContext(id)));
        Assert.False(await dispatcher.TryExecuteAsync(bob, "mail", Array.Empty<string>(), id => State.CreateContext(id)));
        Assert.Single(await _mail.InboxAsync("Bob"));
    }

    [Fact]
    public async Task TheLettersAliasWorksAtThePostOffice()
    {
        var alice = await PlayerAsync("Alice");

        Assert.True(await new LocalCommandDispatcher(State).TryExecuteAsync(alice, "letters", Array.Empty<string>(), id => State.CreateContext(id)));
    }

    // ---- parcels ----

    private Task Send(string player, string command) =>
        MailActions.RunAsync(State, player, command.Split(' ', StringSplitOptions.RemoveEmptyEntries), _world.Output.Add);

    private async Task<(string Alice, string Bob)> BothAtPostAsync()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        return (alice, bob);
    }

    [Fact]
    public async Task AParcelThatIsNotSentKeepsWhatCameToThePileMeanwhile()
    {
        var alice = await PlayerAsync("Alice");
        await _world.SpawnCoinsAsync(alice, CoinMaterial.Gold, 10);
        var parcel = MailParcels.Detach(State, alice, 4, "gold coins", _ => { })!;

        await State.CreateContext(alice).AddCoinsAsync(alice, 5 * 10000);
        parcel.Rollback();

        Assert.Equal(15, _world.AmountIn(alice, "Items/coin.cs"));
    }

    [Fact]
    public async Task CoinsTravelWithALetterAndAreTakenAtThePostOffice()
    {
        var (alice, bob) = await BothAtPostAsync();
        await _world.SpawnCoinsAsync(alice, CoinMaterial.Gold, 10);

        await Send(alice, "give 4 gold coins to Bob : for the ale");

        Assert.Equal(6, _world.AmountIn(alice, "Items/coin.cs"));
        var letter = (await _mail.InboxAsync("Bob")).Single();
        Assert.NotNull(letter.Attachment);
        Assert.Equal("for the ale", letter.Text);

        _world.Output.Clear();
        await Send(bob, "read 1");
        Assert.Contains(_world.Output, l => l.Contains("Attached: 4 gold coins"));

        await Send(bob, "take 1");
        Assert.Equal(4, _world.AmountIn(bob, "Items/coin.cs"));
        Assert.Null((await _mail.InboxAsync("Bob")).Single().Attachment);

        // Taking twice gives nothing more
        await Send(bob, "take 1");
        Assert.Equal(4, _world.AmountIn(bob, "Items/coin.cs"));
    }

    [Fact]
    public async Task AWholeItemLeavesTheSenderAndArrivesWithItsState()
    {
        var (alice, bob) = await BothAtPostAsync();
        await _world.SpawnAsync("Items/iron_sword.cs", alice);

        await Send(alice, "give sword to Bob");

        Assert.Equal(0, _world.AmountIn(alice, "Items/iron_sword.cs"));
        await Send(bob, "take 1");
        Assert.Equal(1, _world.AmountIn(bob, "Items/iron_sword.cs"));
    }

    [Fact]
    public async Task ARefusedLetterGivesTheItemBack()
    {
        var (alice, bob) = await BothAtPostAsync();
        await _world.SpawnCoinsAsync(alice, CoinMaterial.Gold, 10);
        IgnoreList.Add(State.CreateContext(bob).State, "Alice");
        await _accounts.UpdateAsync("Bob", a => a.State[IgnoreList.Key] = System.Text.Json.JsonSerializer.SerializeToElement(new[] { "alice" }));

        await Send(alice, "give 4 gold coins to Bob");

        Assert.Equal(10, _world.AmountIn(alice, "Items/coin.cs"));
        Assert.Empty(await _mail.InboxAsync("Bob"));
    }

    [Fact]
    public async Task ARecipientWhoIsOnlineAndIgnoresTheSenderGetsNeitherLetterNorParcel()
    {
        var (alice, bob) = await BothAtPostAsync();
        await _world.SpawnCoinsAsync(alice, CoinMaterial.Gold, 10);
        // Only the live state: the account file has not been saved with the ignore yet
        IgnoreList.Add(State.CreateContext(bob).State, "Alice");

        await Send(alice, "send bob hello");
        await Send(alice, "give 4 gold coins to Bob");

        Assert.Empty(await _mail.InboxAsync("Bob"));
        Assert.Equal(10, _world.AmountIn(alice, "Items/coin.cs"));
    }

    [Fact]
    public async Task ASecondLetterTooSoonKeepsTheItem()
    {
        var (alice, _) = await BothAtPostAsync();
        await _world.SpawnCoinsAsync(alice, CoinMaterial.Gold, 10);
        await Send(alice, "send bob hello");

        await Send(alice, "give 4 gold coins to Bob");

        Assert.Equal(10, _world.AmountIn(alice, "Items/coin.cs"));
    }

    [Fact]
    public async Task ALetterWithAParcelCannotBeThrownAwayUntilItIsTaken()
    {
        var (alice, bob) = await BothAtPostAsync();
        await _world.SpawnCoinsAsync(alice, CoinMaterial.Gold, 10);
        await Send(alice, "give 4 gold coins to Bob");

        await Send(bob, "delete 1");
        Assert.Single(await _mail.InboxAsync("Bob"));

        await Send(bob, "take 1");
        await Send(bob, "delete 1");
        Assert.Empty(await _mail.InboxAsync("Bob"));
    }

    [Fact]
    public async Task YouCannotSendWhatYouDoNotHaveOrWear()
    {
        var (alice, _) = await BothAtPostAsync();
        _world.Output.Clear();

        await Send(alice, "give unicorn to Bob");

        Assert.Contains(_world.Output, l => l.Contains("not carrying"));
        Assert.Empty(await _mail.InboxAsync("Bob"));
    }
}
