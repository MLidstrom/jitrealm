using JitRealm.Mud.Configuration;
using Xunit;

namespace JitRealm.Tests;

public sealed class MemoryRetentionTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("own_dialog", 1)]
    [InlineData("conversation", 7)]
    [InlineData("combat", 90)]
    [InlineData("witnessed_death", 180)]
    [InlineData("gift_received", 180)]
    [InlineData("witnessed_combat", 7)]
    [InlineData("interaction", 7)]
    public void EachKindOfMemoryExpires(string kind, int days)
    {
        Assert.Equal(Now.AddDays(days), new MemoryRetentionSettings().ExpiresAt(kind, Now));
    }

    [Fact]
    public void ZeroAndUnknownKindsAreKeptForever()
    {
        var retention = new MemoryRetentionSettings { CombatDays = 0 };

        Assert.Null(retention.ExpiresAt("combat", Now));
        Assert.Null(retention.ExpiresAt("something_else", Now));
    }

    [Fact]
    public async Task PurgingRunsAtOnceWithTheConfiguredLimit()
    {
        var memory = new InMemoryNpcMemory();
        await using var system = memory.CreateSystem(new MemorySettings { MaxMemoriesPerNpc = 42 });

        system.StartPurging();

        Assert.Equal(42, await memory.Trimmed.Task.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task AnIntervalOfZeroStartsNoPurging()
    {
        await using var system = new InMemoryNpcMemory().CreateSystem(new MemorySettings { PurgeIntervalMinutes = 0 });

        system.StartPurging();

        Assert.False(system.IsPurging);
    }
}
