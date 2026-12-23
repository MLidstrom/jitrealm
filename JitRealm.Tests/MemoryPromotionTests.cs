using JitRealm.Mud;
using JitRealm.Mud.AI;
using JitRealm.Mud.Configuration;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// What an NPC remembers of a fight or a gift: aimed at it, or only seen.
/// </summary>
public sealed class MemoryPromotionTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private string _player = null!;
    private string _target = null!;
    private string _bystander = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
        _player = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        _target = await _world.SpawnLivingAsync();
        _bystander = await _world.SpawnLivingAsync();
        _world.AddSession(_player, "Alice");
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private NpcMemoryWrite? MemoryOf(string observerId, RoomEvent roomEvent) =>
        MemoryPromotionRules.TryCreateObserverMemory(
            _world.State, observerId, _world.State.Objects!.Get<IMudObject>(observerId)!,
            roomEvent, TestWorld.Hub, new MemoryRetentionSettings());

    private RoomEvent Fight(string? targetId, string target) => new()
    {
        Type = RoomEventType.Combat,
        ActorId = _player,
        ActorName = "Alice",
        Target = target,
        TargetId = targetId
    };

    [Fact]
    public void OnlyTheOneAttackedRemembersBeingAttacked()
    {
        var fight = Fight(_target, "a dummy");

        Assert.Equal("combat", MemoryOf(_target, fight)!.Kind);
        Assert.Contains("Was attacked by Alice", MemoryOf(_target, fight)!.Content);

        var seen = MemoryOf(_bystander, fight)!;
        Assert.Equal("witnessed_combat", seen.Kind);
        Assert.DoesNotContain("Was attacked", seen.Content);
        Assert.Contains("Saw Alice attack a dummy", seen.Content);
        Assert.True(seen.Importance < MemoryOf(_target, fight)!.Importance);
        Assert.NotNull(seen.ExpiresAt);
    }

    [Fact]
    public void WhatAPlayerDidToAnNpcItReactedToIsRememberedAsAnInteraction()
    {
        var emote = new RoomEvent
        {
            Type = RoomEventType.Emote,
            ActorId = _player,
            ActorName = "Alice",
            Target = "dummy",
            TargetId = _target,
            Message = "pats you on the shoulder"
        };

        var memory = MemoryPromotionRules.CreateInteractionMemory(
            _world.State, _target, emote, TestWorld.Hub, new MemoryRetentionSettings())!;

        Assert.Equal("interaction", memory.Kind);
        Assert.Equal("Alice", memory.SubjectPlayer);
        Assert.Equal(40, memory.Importance);
        Assert.Contains("pats you on the shoulder", memory.Content);
        Assert.NotNull(memory.ExpiresAt);

        // Not a player: nothing to remember it about
        Assert.Null(MemoryPromotionRules.CreateInteractionMemory(
            _world.State, _target, new RoomEvent { Type = emote.Type, ActorId = _bystander, ActorName = "Bob", Target = emote.Target, TargetId = emote.TargetId, Message = emote.Message }, TestWorld.Hub, new MemoryRetentionSettings()));
    }

    [Fact]
    public void AnEventWithoutAnIdIsMatchedOnTheName()
    {
        var obj = _world.State.Objects!.Get<IMudObject>(_target)!;

        Assert.Equal("combat", MemoryOf(_target, Fight(null, obj.Name))!.Kind);
        Assert.Equal("witnessed_combat", MemoryOf(_target, Fight(null, "someone else"))!.Kind);
        Assert.Equal("witnessed_combat", MemoryOf(_target, Fight(null, ""))!.Kind);
    }

    [Fact]
    public void OnlyTheOneGivenSomethingRemembersTheGift()
    {
        var gift = new RoomEvent
        {
            Type = RoomEventType.ItemGiven,
            ActorId = _player,
            ActorName = "Alice",
            Target = "dummy",
            TargetId = _target,
            Message = "a flower"
        };

        Assert.Equal("gift_received", MemoryOf(_target, gift)!.Kind);
        Assert.Null(MemoryOf(_bystander, gift));
    }

    [Fact]
    public void AWitnessedDeathIsStillRememberedByEveryone()
    {
        var death = new RoomEvent { Type = RoomEventType.Death, ActorId = _player, ActorName = "Alice" };

        Assert.Equal("witnessed_death", MemoryOf(_target, death)!.Kind);
        Assert.Equal("witnessed_death", MemoryOf(_bystander, death)!.Kind);
    }
}
