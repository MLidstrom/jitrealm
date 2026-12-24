using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Security;
using JitRealm.Mud.Social;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Network;

// The work of each game tick: world changes, heartbeats, callouts, messages and combat.
public sealed partial class GameServer
{
    private async Task ApplyWorldChangesAsync(WorldWatcher watcher)
    {
        try
        {
            if (await watcher.ApplyAsync(_state) is not { } result)
                return;

            foreach (var session in _state.Sessions.GetAll().Where(s => s.IsWizard))
            {
                foreach (var line in WorldWatcher.Describe(result))
                    await session.WriteLineAsync(line);
            }
        }
        catch (Exception ex)
        {
            Log.For("World").LogError(ex, "Applying changed world files failed");
        }
    }

    // A room that was loaded may have had a floor plan with a fault
    private async Task ReportFloorPlanFaultsAsync()
    {
        foreach (var line in _state.FloorPlans.TakeReports())
        {
            foreach (var session in _state.Sessions.GetAll().Where(s => s.IsWizard))
                await session.WriteLineAsync(line);
        }
    }

    private int ProcessHeartbeats()
    {
        var dueObjects = _state.Heartbeats.GetDueHeartbeats();

        foreach (var objectId in dueObjects)
        {
            var obj = _state.Objects!.Get<IMudObject>(objectId);
            if (obj is IHeartbeat heartbeat)
            {
                var ctx = CreateContextFor(objectId);
                SafeInvoker.TryInvokeHeartbeat(() => heartbeat.Heartbeat(ctx), $"Heartbeat in {objectId}");
            }
        }

        return dueObjects.Count;
    }

    private int ProcessCallOuts()
    {
        var dueCallouts = _state.CallOuts.GetDueCallouts();

        foreach (var callout in dueCallouts)
        {
            var obj = _state.Objects!.Get<IMudObject>(callout.TargetId);
            if (obj is null) continue;

            var ctx = CreateContextFor(callout.TargetId);

            SafeInvoker.TryInvokeCallout(
                () =>
                {
                    if (!CallOutInvoker.TryInvoke(obj, callout, ctx,
                            msg => Log.For("CallOut").LogError("{TargetId}: {Message}", callout.TargetId, msg)))
                    {
                        Log.For("CallOut").LogError("{TargetId}: method '{Method}' not found", callout.TargetId, callout.MethodName);
                    }
                },
                $"CallOut {callout.MethodName} in {callout.TargetId}");
        }

        return dueCallouts.Count;
    }

    private DateTimeOffset _nextIdleCheck;

    /// <summary>Marks players who have been without input for AutoAfkMinutes as away. Runs every ten seconds.</summary>
    private void CheckIdlePlayers()
    {
        var now = _clock.Now;
        if (now < _nextIdleCheck) return;
        _nextIdleCheck = now.AddSeconds(10);

        var limit = TimeSpan.FromMinutes(_settings.Player.AutoAfkMinutes);
        var playerIds = _state.Sessions.GetAll().Where(s => s.IsConnected && s.PlayerId is not null).Select(s => s.PlayerId!);
        IdleMonitor.Check(_state, playerIds, now, limit);
    }

    private void DeliverMessages()
    {
        var messages = _state.Messages.Drain();

        foreach (var msg in messages)
        {
            // Route messages to appropriate sessions
            switch (msg.Type)
            {
                case MessageType.Tell:
                case MessageType.Notice:
                    // Direct message to a player
                    var targetSession = msg.ToId is not null
                        ? _state.Sessions.GetByPlayerId(msg.ToId)
                        : null;
                    if (targetSession is not null && !IgnoreList.Blocks(_state, msg.ToId, msg.FromId))
                    {
                        var formatted = MessageText.Render(_state, msg, msg.ToId);
                        _ = targetSession.WriteLineAsync(formatted);
                    }
                    break;

                case MessageType.Say:
                case MessageType.Emote:
                    // Room broadcast
                    if (msg.RoomId is not null)
                    {
                        var formatted = MessageText.Render(_state, msg);

                        var sessions = _state.Sessions.GetSessionsInRoom(msg.RoomId, _state.Containers.GetContainer);
                        foreach (var session in sessions)
                        {
                            // Don't echo room messages back to the sender
                            if (session.PlayerId == msg.FromId) continue;
                            if (IgnoreList.Blocks(_state, session.PlayerId, msg.FromId)) continue;
                            _ = session.WriteLineAsync(formatted);
                        }
                    }
                    break;
            }
        }
    }

    private void ProcessCombat()
    {
        void SendMessage(string targetId, string message)
        {
            var targetSession = _state.Sessions.GetByPlayerId(targetId);
            if (targetSession is not null)
            {
                _ = targetSession.WriteLineAsync(message);
            }
        }

        var deaths = _state.Combat.ProcessCombatRounds(_state, _clock, SendMessage);

        foreach (var (killerId, victimId) in deaths)
        {
            CombatRewards.HandleDeath(_state, _clock, killerId, victimId, _state.Containers.GetContainer(victimId));
        }
    }
}
