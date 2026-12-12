using JitRealm.Mud.AI;
using Xunit;

namespace JitRealm.Tests;

public sealed class WorkingMemoryTests
{
    private static NpcWorkingMemoryEntry Entry(string content, DateTimeOffset at, string npc = "npcs/a.cs#000001") =>
        new(npc, "observed", content, "Botolf", null, at, at.AddMinutes(10));

    [Fact]
    public async Task TheSameThingSeenAgainWithinAMinuteIsOneRow_ButNotAfterwardsOrForAnotherNpc()
    {
        await using var system = new InMemoryNpcMemory().CreateSystem();
        var t = DateTimeOffset.UtcNow;

        Assert.True(system.TryEnqueueWorkingMemory(Entry("Botolf looks at young woman", t)));
        Assert.False(system.TryEnqueueWorkingMemory(Entry("Botolf looks at young woman", t.AddSeconds(20))));
        Assert.False(system.TryEnqueueWorkingMemory(Entry("Botolf looks at young woman", t.AddSeconds(50))));
        Assert.True(system.TryEnqueueWorkingMemory(Entry("Botolf waves", t.AddSeconds(30))));
        Assert.True(system.TryEnqueueWorkingMemory(Entry("Botolf looks at young woman", t.AddSeconds(30), "npcs/b.cs#000001")));
        Assert.True(system.TryEnqueueWorkingMemory(Entry("Botolf looks at young woman", t.AddSeconds(61))));
    }
}
