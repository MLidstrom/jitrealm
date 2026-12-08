using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

public sealed class NpcRecentActionsTests
{
    [Fact]
    public async Task Destruct_ForgetsWhatTheNpcSaidAndDid()
    {
        using var world = await TestWorld.CreateAsync();
        var npc = await world.SpawnLivingAsync();
        var other = await world.SpawnLivingAsync();
        var recent = world.State.NpcRecentActions;
        recent.TrackSpeech(npc, "Welcome, traveller!");
        recent.TrackEmote(npc, "waves warmly");
        recent.TrackSpeech(other, "Welcome, traveller!");

        Assert.True(recent.IsSpeechTooSimilar(npc, "welcome traveller"));
        Assert.True(recent.IsEmoteTooSimilar(npc, "waves warmly"));

        world.State.Objects!.Destruct(npc, world.State);

        Assert.Empty(recent.GetRecentSpeech(npc));
        Assert.False(recent.IsEmoteTooSimilar(npc, "waves warmly"));
        Assert.Single(recent.GetRecentSpeech(other));
    }
}
