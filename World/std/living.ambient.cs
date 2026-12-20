using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using JitRealm.Mud;
using JitRealm.Mud.AI;

/// <summary>Small unprompted actions: ambient emotes and the helpers they share with NPC code.</summary>
public abstract partial class LivingBase
{
    /// <summary>
    /// Whether the text asks something. Words count only as whole words, so "whom" is not "who".
    /// </summary>
    public static bool LooksLikeQuestion(string? text) =>
        !string.IsNullOrWhiteSpace(text) &&
        (text.Contains('?') ||
         MentionsAny(text, "who", "what", "where", "why", "how", "your name", "are you", "your interests"));

    /// <summary>
    /// Whether the text contains any of the phrases as whole words.
    /// </summary>
    public static bool MentionsAny(string? text, params string[] phrases) =>
        !string.IsNullOrWhiteSpace(text) && phrases.Any(phrase => MentionsPhrase(text, phrase));

    /// <summary>
    /// The players in this NPC's room (NPCs and monsters are not an audience).
    /// </summary>
    protected IReadOnlyList<IPlayer> PlayersInRoom(IMudContext ctx)
    {
        var myId = ctx.CurrentObjectId;
        var roomId = myId is null ? null : ctx.World.GetObjectLocation(myId);
        if (roomId is null)
            return Array.Empty<IPlayer>();

        return ctx.World.GetRoomContents(roomId)
            .Select(id => ctx.World.GetObject<IPlayer>(id))
            .Where(p => p is not null && p.IsAlive)
            .Select(p => p!)
            .ToList();
    }

    /// <summary>Whether someone is there who could notice this living (not away, not asleep).</summary>
    protected bool HasPlayersInRoom(IMudContext ctx) => AudienceInRoom(ctx).Count > 0;

    /// <summary>
    /// A one-off LLM question outside the event flow (ambient emote, whisper). It gives way to
    /// replies in progress, keeps the cooldown, is visible in <c>trace</c> and counts as a response.
    /// Returns null when it is not the right moment or the model said nothing.
    /// </summary>
    protected async Task<string?> AskLlmQuietlyAsync(IMudContext ctx, string label, string userPrompt)
    {
        if (this is not ILlmNpc llmNpc || !IsAlive || !ctx.IsLlmEnabled)
            return null;
        if (_isProcessingLlm || _pendingLlmEvent is not null)
            return null;
        if (LlmCooldownSeconds > 0 && (GameNow - _lastLlmResponseTime).TotalSeconds < LlmCooldownSeconds)
            return null;

        _isProcessingLlm = true;
        try
        {
            ctx.Trace(TraceCategory.Llm, $"CALLING LLM for {label}");
            var response = await ctx.LlmCompleteAsync(llmNpc.SystemPrompt, userPrompt);
            if (string.IsNullOrWhiteSpace(response))
            {
                ctx.Trace(TraceCategory.Llm, $"RESPONSE ({label}): (empty)");
                return null;
            }

            ctx.Trace(TraceCategory.Llm, $"RESPONSE ({label}): {response.Replace("\n", " ")[..Math.Min(100, response.Replace("\n", " ").Length)]}");
            _lastLlmResponseTime = GameNow;
            return response.Trim();
        }
        finally
        {
            _isProcessingLlm = false;
        }
    }

    // Words an ambient emote must not contain: it may neither move the NPC nor handle items
    private static readonly string[] ForbiddenAmbientWords =
    {
        "walk", "walks", "walking", "go", "goes", "going", "move", "moves", "moving", "heads toward",
        "travel", "travels", "leave", "leaves", "leaving", "enter", "enters", "entering",
        "pick up", "picks up", "take", "takes", "grab", "grabs", "drop", "drops", "give", "gives"
    };

    /// <summary>At least this long between two ambient emotes of the same character, however they are triggered.</summary>
    protected const double AmbientEmotePauseSeconds = 30.0;

    private DateTime _lastAmbientEmoteAt = DateTime.MinValue;

    /// <summary>
    /// Whether it is time for another ambient emote; if so, the pause starts now.
    /// </summary>
    private bool TakeAmbientEmoteTurn(IMudContext ctx)
    {
        var now = GameNow;
        if ((now - _lastAmbientEmoteAt).TotalSeconds < AmbientEmotePauseSeconds)
            return false;

        // Nobody has turned to this living: no gestures for the room
        if (!TakeInitiative(ctx))
            return false;

        _lastAmbientEmoteAt = now;
        return true;
    }

    /// <summary>
    /// A small idle action for characters without an LLM: with the given chance (0-1) per call,
    /// one of the actions as an emote, but only while a player is there to see it.
    /// </summary>
    protected void IdleEmote(IMudContext ctx, double chance, IReadOnlyList<string> actions)
    {
        if (actions.Count == 0 || Random.Shared.NextDouble() >= chance || !HasPlayersInRoom(ctx))
            return;
        if (!TakeAmbientEmoteTurn(ctx))
            return;

        ctx.Emote(actions[Random.Shared.Next(actions.Count)]);
    }

    /// <summary>
    /// Say something small and in character when nothing else is going on: ask the model for one
    /// passive emote, or use one of <paramref name="fallbacks"/> if it gives nothing usable.
    /// Does nothing if no player is there to see it.
    /// </summary>
    protected async Task AmbientEmoteAsync(IMudContext ctx, IReadOnlyList<string> fallbacks)
    {
        if (!HasPlayersInRoom(ctx) || !TakeAmbientEmoteTurn(ctx))
            return;

        string? emote = null;
        try
        {
            var npcContext = await ctx.BuildNpcContextAsync(this);
            var prompt =
                $"Generate exactly ONE brief ambient emote for {NpcIdentity} based on the surroundings.\n" +
                "The emote should fit the character. Consider the location, who is present, time of day and recent events.\n\n" +
                "RULES:\n" +
                "- Output ONLY the action in third person (e.g. \"adjusts her hair thoughtfully.\")\n" +
                "- Under 15 words. NO speech, NO quotes, NO asterisks\n" +
                "- NEVER use movement verbs (walks, goes, heads, leaves, enters) or item verbs (picks up, takes, grabs, drops, gives)\n" +
                "- Only passive, observational actions: looks, glances, smiles, hums, sighs\n\n" +
                $"Current context:\n{npcContext.BuildEnvironmentDescription()}";

            var response = await AskLlmQuietlyAsync(ctx, "ambient emote", prompt);
            if (response is not null)
            {
                var candidate = response.Trim('*', '"', ' ');
                if (IsUsableAmbientEmote(candidate))
                    emote = candidate;
            }
        }
        catch (Exception ex)
        {
            LogNpcProblem("Ambient emote failed", ex);
        }

        if (emote is null && fallbacks.Count > 0)
            emote = fallbacks[Random.Shared.Next(fallbacks.Count)];
        if (emote is not null)
            ctx.Emote(emote);
    }

    private static bool IsUsableAmbientEmote(string emote)
    {
        if (emote.Length == 0 || emote.Length >= 200 || emote.Contains('"') || emote.Contains('\n'))
            return false;

        if (MentionsAny(emote, ForbiddenAmbientWords))
            return false;

        // Debug-like output ("foods: none", "{}", "null")
        return !Regex.IsMatch(emote, @":\s*(none|true|false|null|\[\]|\{\}|0)\b", RegexOptions.IgnoreCase) &&
               !(emote.Contains(':') && !emote.Contains(' '));
    }
}
