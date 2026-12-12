using JitRealm.Mud.AI;
using JitRealm.Mud.Configuration;
using Xunit;

namespace JitRealm.Tests;

public sealed class MemoryShutdownTests
{
    private sealed class RecordingMemory : InMemoryNpcMemory
    {
        public List<NpcMemoryWrite> Written { get; } = new();
        public List<NpcWorkingMemoryEntry> WorkingWritten { get; } = new();

        public override Task AddAsync(NpcMemoryWrite write, CancellationToken cancellationToken = default)
        {
            lock (Written) Written.Add(write);
            return Task.CompletedTask;
        }

        public override Task AddAsync(NpcWorkingMemoryEntry entry, CancellationToken cancellationToken = default)
        {
            lock (WorkingWritten) WorkingWritten.Add(entry);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task QueuedWritesReachTheStoreWhenTheSystemIsDisposed()
    {
        var store = new RecordingMemory();
        var system = store.CreateSystem(new MemorySettings { MaxWritesPerSecond = 100 });

        for (var i = 0; i < 30; i++)
        {
            Assert.True(system.TryEnqueueMemoryWrite(
                new NpcMemoryWrite(Guid.NewGuid(), "npc", null, null, null, "conversation", 30, [], $"memory {i}", null, null)));
            Assert.True(system.TryEnqueueWorkingMemory(
                new NpcWorkingMemoryEntry("npc", "observed", $"event {i}", null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(10))));
        }

        await system.DisposeAsync();

        Assert.Equal(30, store.Written.Count);
        Assert.Equal(30, store.WorkingWritten.Count);
    }

    [Fact]
    public async Task ShutdownDoesNotWaitLongerThanTheLimitForASlowStore()
    {
        var store = new SlowMemory();
        var system = store.CreateSystem();
        system.ShutdownDrainTimeout = TimeSpan.FromMilliseconds(200);
        system.TryEnqueueMemoryWrite(
            new NpcMemoryWrite(Guid.NewGuid(), "npc", null, null, null, "conversation", 30, [], "x", null, null));
        await store.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var started = DateTime.UtcNow;
        await system.DisposeAsync();

        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(20)); // the store would take a minute
    }

    private sealed class SlowMemory : InMemoryNpcMemory
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async Task AddAsync(NpcMemoryWrite write, CancellationToken cancellationToken = default)
        {
            Started.TrySetResult();
            await Task.Delay(TimeSpan.FromMinutes(1), cancellationToken);
        }
    }
}
