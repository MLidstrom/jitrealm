using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JitRealm.Mud;
using JitRealm.Mud.AI;

/// <summary>Who the NPC is talking to.</summary>
public abstract partial class LivingBase
{
    /// <summary>
    /// Check if this NPC is currently engaged with a specific player.
    /// Engagement expires after EngagementTimeoutSeconds.
    /// </summary>
    protected bool IsEngagedWith(string playerKey)
    {
        if (!_engagedWith.TryGetValue(playerKey, out var lastInteraction))
            return false;

        var elapsed = (DateTime.UtcNow - lastInteraction).TotalSeconds;
        if (elapsed > EngagementTimeoutSeconds)
        {
            _engagedWith.Remove(playerKey);
            return false;
        }
        return true;
    }

    /// <summary>
    /// Engage this NPC with a player (called when NPC responds or is directly addressed).
    /// </summary>
    protected void EngageWith(string playerKey)
    {
        _engagedWith[playerKey] = DateTime.UtcNow;
    }

    /// <summary>
    /// Clear engagement with a player (called on departure).
    /// </summary>
    protected void DisengageFrom(string playerKey)
    {
        _engagedWith.Remove(playerKey);
    }

    /// <summary>
    /// Check if a speech message directly mentions this NPC by name or alias.
    /// </summary>
    protected bool IsSpeechDirectlyAddressed(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return false;

        var msgLower = message.ToLowerInvariant();

        // Check if our name is mentioned
        if (msgLower.Contains(Name.ToLowerInvariant()))
            return true;

        // Check if any alias is mentioned
        foreach (var alias in Aliases)
        {
            if (msgLower.Contains(alias.ToLowerInvariant()))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Check if the NPC is alone with the speaker in the room (1:1 conversation).
    /// When only two living beings are present, speech is considered directed.
    /// </summary>
    protected bool IsAloneWithSpeaker(string speakerId, IMudContext ctx)
    {
        // Get our current room
        var myId = ctx.CurrentObjectId;
        if (string.IsNullOrEmpty(myId)) return false;

        var roomId = ctx.World.GetObjectLocation(myId);
        if (string.IsNullOrEmpty(roomId)) return false;

        // Get all objects in the room
        var contents = ctx.World.GetRoomContents(roomId);

        // Count living beings (ILiving) in the room
        int livingCount = 0;
        bool speakerPresent = false;
        bool weArePresent = false;

        foreach (var objId in contents)
        {
            var obj = ctx.World.GetObject<ILiving>(objId);
            if (obj is not null)
            {
                livingCount++;
                if (objId == speakerId) speakerPresent = true;
                if (objId == myId) weArePresent = true;
            }
        }

        // 1:1 conversation: exactly 2 living beings, both are us and the speaker
        return livingCount == 2 && speakerPresent && weArePresent;
    }
}
