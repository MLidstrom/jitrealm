using System.Text.RegularExpressions;

namespace JitRealm.Mud.AI;

/// <summary>Parsing LLM responses into actions and cleaning speech and emotes.</summary>
public sealed partial class NpcCommandExecutor
{
    /// <summary>
    /// Parse an LLM response and execute actions in sequential order.
    /// Emotes (*asterisks*), commands ([cmd:...]), and speech ("quotes") are all
    /// executed in the order they appear in the response.
    /// </summary>
    /// <param name="npcId">The NPC executing the actions.</param>
    /// <param name="response">The LLM response to parse and execute.</param>
    /// <param name="canSpeak">Whether the NPC can speak.</param>
    /// <param name="canEmote">Whether the NPC can emote.</param>
    /// <param name="interactorId">Optional ID of who the NPC is responding to (for "player" resolution).</param>
    public async Task ExecuteLlmResponseAsync(string npcId, string response, bool canSpeak, bool canEmote, string? interactorId = null)
    {
        if (string.IsNullOrWhiteSpace(response))
            return;

        // Store the interactor so give/other commands can use it for "player" resolution
        _currentInteractorId = interactorId;

        try
        {
            // Goal and plan markups don't produce visible actions
            await ProcessGoalMarkupsAsync(npcId, response);
            await ProcessPlanMarkupsAsync(npcId, response);

            var actions = FindActions(response);

            // If no actions found, treat the whole response (without markup) as speech
            if (actions.Count == 0)
            {
                if (canSpeak)
                    await TrySayAsync(npcId, StripMarkup(response));
                return;
            }

            await ExecuteActionsAsync(npcId, response, actions, canSpeak, canEmote);
        }
        finally
        {
            // Clear the interactor context
            _currentInteractorId = null;
        }
    }

    private readonly record struct ResponseAction(int Position, bool IsCommand, string Content, int EndPosition);

    /// <summary>
    /// Collect command and emote elements in order of appearance, without overlaps.
    /// </summary>
    private static List<ResponseAction> FindActions(string response)
    {
        var actions = new List<ResponseAction>();

        // Command markups [cmd:...]
        foreach (Match match in CommandMarkupPattern.Matches(response))
        {
            var command = match.Groups[1].Value.Trim();
            var cmdName = command.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToLowerInvariant();
            if (cmdName is not null && !ForbiddenCommands.Contains(cmdName))
                actions.Add(new ResponseAction(match.Index, true, command, match.Index + match.Length));
        }

        // Emote patterns *emote* or [emote]
        foreach (Match match in EmotePattern.Matches(response))
        {
            if (IsMarkup(match.Value))
                continue;

            // Groups[2] = *asterisks*, Groups[3] = [brackets]
            var emoteText = (match.Groups[2].Success ? match.Groups[2] : match.Groups[3]).Value.Trim();
            if (!string.IsNullOrWhiteSpace(emoteText))
                actions.Add(new ResponseAction(match.Index, false, emoteText, match.Index + match.Length));
        }

        actions.Sort((a, b) => a.Position.CompareTo(b.Position));

        // Remove overlapping actions (keep the first one at each position)
        var result = new List<ResponseAction>();
        var lastEnd = 0;
        foreach (var action in actions)
        {
            if (action.Position >= lastEnd)
            {
                result.Add(action);
                lastEnd = action.EndPosition;
            }
        }

        return result;
    }

    // Command, goal, plan and step markups are not emotes
    private static bool IsMarkup(string value)
    {
        foreach (var kind in new[] { "cmd:", "goal:", "plan:", "step:" })
        {
            if (value.StartsWith("[" + kind, StringComparison.OrdinalIgnoreCase) ||
                value.StartsWith("{" + kind, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static string StripMarkup(string text)
    {
        text = CommandMarkupPattern.Replace(text, " ");
        text = GoalMarkupPattern.Replace(text, " ");
        text = PlanMarkupPattern.Replace(text, " ");
        return StepActionPattern.Replace(text, " ").Trim();
    }

    // Execute actions in order, with any speech found between them
    private async Task ExecuteActionsAsync(
        string npcId, string response, List<ResponseAction> actions, bool canSpeak, bool canEmote)
    {
        const int maxActions = 3;
        const int maxCommands = 2; // failed ones count too: each may change something or cost a lookup
        var commands = 0;
        var executed = 0;
        var currentPos = 0;

        foreach (var action in actions)
        {
            if (executed >= maxActions)
                break;

            // Speech BEFORE this action
            if (action.Position > currentPos && canSpeak &&
                await TrySayAsync(npcId, StripMarkup(response[currentPos..action.Position])))
            {
                if (++executed >= maxActions)
                    break;
            }

            var skipped = action.IsCommand && !IsTalk(action.Content) && ++commands > maxCommands;
            if (!skipped && await ExecuteActionAsync(npcId, action, canSpeak, canEmote))
                executed++;

            currentPos = action.EndPosition;
        }

        // Remaining speech after the last action
        if (executed < maxActions && currentPos < response.Length && canSpeak)
            await TrySayAsync(npcId, StripMarkup(response[currentPos..]));
    }

    // [cmd:say] and [cmd:emote] are words, not commands that change anything
    private static bool IsTalk(string command) =>
        command.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries)[0].ToLowerInvariant() is "say" or "'" or "emote" or "me";

    // Returns true if the action counts toward the action limit
    private async Task<bool> ExecuteActionAsync(string npcId, ResponseAction action, bool canSpeak, bool canEmote)
    {
        if (action.IsCommand)
        {
            // [cmd:say] and [cmd:emote] are cleaned like quoted speech and *emotes*
            var parts = action.Content.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            var text = parts.Length > 1 ? parts[1] : "";

            return parts[0].ToLowerInvariant() switch
            {
                "say" or "'" => canSpeak && await TrySayAsync(npcId, text),
                "emote" or "me" => await TryEmoteAsync(npcId, text, canEmote),
                "sit" or "stand" when _currentInteractorId is null && HasJustSatOrStood(npcId) => false,
                _ => await ExecuteAsync(npcId, action.Content)
            };
        }

        // The "emote" may actually be speech wrapped in asterisks
        if (canSpeak && LooksLikeSpeech(action.Content))
            return await TrySayAsync(npcId, action.Content);

        return await TryEmoteAsync(npcId, action.Content, canEmote);
    }

    // Returns true if there was something to do
    private async Task<bool> TryEmoteAsync(string npcId, string text, bool canEmote)
    {
        if (!canEmote)
            return false;

        var emoteText = CleanEmote(text);
        if (string.IsNullOrWhiteSpace(emoteText))
            return false;

        await ExecuteAsync(npcId, $"emote {emoteText}");
        return true;
    }

    // Returns true if there was something to say
    private async Task<bool> TrySayAsync(string npcId, string text)
    {
        var speech = CleanSpeech(text);
        if (string.IsNullOrEmpty(speech))
            return false;

        await ExecuteAsync(npcId, $"say {TruncateSpeech(speech)}");
        return true;
    }

    /// <summary>
    /// Check if text inside emote markers (*...*) is actually speech.
    /// LLMs sometimes wrap speech in asterisks like *"Hello!"*
    /// </summary>
    private static bool LooksLikeSpeech(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var trimmed = text.Trim();

        // If it starts with a quote, it's probably speech
        if (trimmed.StartsWith('"') || trimmed.StartsWith('"') || trimmed.StartsWith('\''))
            return true;

        // If it ends with a quote and contains mostly dialogue-like content
        if (trimmed.EndsWith('"') || trimmed.EndsWith('"') || trimmed.EndsWith('\''))
            return true;

        // Words without quotes: an action is told in the third person and asks nothing
        return SpokenPattern.IsMatch(trimmed);
    }

    // A question, "I" anywhere but first ("I smile" is an emote in the wrong person), or an opening
    // that only speech has
    private static readonly Regex SpokenPattern = new(
        @"\?(\s|$)|(?<=\s)(?-i:I)(?![\w])|^I['’](m|ve|ll|d)(?![\w])|^(aye|nay|reckon|well,|ah,|oh,|hello|good (day|morning|evening))(?![\w])",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    /// Clean and prepare speech text for the say command.
    /// Strips surrounding quotes and handles common LLM formatting issues.
    /// Also handles the case where LLM duplicates speech (quoted then unquoted).
    /// </summary>
    private static string CleanSpeech(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var cleaned = text.Trim();

        // Handle the common LLM pattern where speech is quoted and then duplicated without quotes:
        // "Hello there!" Hello there!
        // First, try to extract just the content inside the first complete quoted section
        if (cleaned.StartsWith('"') || cleaned.StartsWith('"'))
        {
            // Find the closing quote (handle both regular and smart quotes)
            var closeQuoteIdx = -1;
            for (var i = 1; i < cleaned.Length; i++)
            {
                if (cleaned[i] == '"' || cleaned[i] == '"')
                {
                    closeQuoteIdx = i;
                    break;
                }
            }

            if (closeQuoteIdx > 1)
            {
                // Extract just the quoted content
                cleaned = cleaned[1..closeQuoteIdx].Trim();

                // If it's just punctuation or empty, return empty
                if (string.IsNullOrWhiteSpace(cleaned) || cleaned.All(c => !char.IsLetterOrDigit(c)))
                    return string.Empty;

                return cleaned;
            }
        }

        // No proper quoted section found - strip any leading/trailing quotes
        if (cleaned.StartsWith('"') && cleaned.EndsWith('"') && cleaned.Length > 2)
        {
            cleaned = cleaned[1..^1].Trim();
        }
        else if (cleaned.StartsWith('"'))
        {
            cleaned = cleaned[1..].Trim();
        }
        else if (cleaned.EndsWith('"'))
        {
            cleaned = cleaned[..^1].Trim();
        }

        // Also handle smart quotes
        cleaned = cleaned.TrimStart('"', '"').TrimEnd('"', '"').Trim();

        // If it's just punctuation or empty, return empty
        if (string.IsNullOrWhiteSpace(cleaned) || cleaned.All(c => !char.IsLetterOrDigit(c)))
            return string.Empty;

        // Reject speech that starts with asterisk (it's an emote, not speech)
        // This catches cases like: "* gestures to the chair" which should be an emote
        if (cleaned.StartsWith('*') || cleaned.StartsWith("* "))
            return string.Empty;

        // Reject speech that contains emote patterns (LLM mixed formats)
        // e.g., "Hello! *waves*" - the emote should be separate
        if (cleaned.Contains(" *") && cleaned.Contains("* "))
            return string.Empty;

        return cleaned;
    }

    /// <summary>
    /// Clean emote text - remove any inner asterisks or brackets the LLM may have added.
    /// Also filters out status-like responses that LLMs sometimes generate.
    /// </summary>
    private static string CleanEmote(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        // Remove asterisks and brackets that might be nested
        var cleaned = text.Replace("*", "").Replace("[", "").Replace("]", "").Trim();

        // If it's just punctuation or empty, return empty
        if (string.IsNullOrWhiteSpace(cleaned) || cleaned.All(c => !char.IsLetterOrDigit(c)))
            return string.Empty;

        // Filter out status-like responses (LLM sometimes generates debug/inventory output)
        var lower = cleaned.ToLowerInvariant();
        if (lower.Contains(": none") || lower.Contains(":none") ||
            lower.Contains(": true") || lower.Contains(": false") ||
            lower.Contains(": null") || lower.Contains(": []") ||
            lower.Contains(": {}") || lower.Contains(": 0") ||
            (lower.Contains(":") && !lower.Contains(" ")))
        {
            return string.Empty;
        }

        // Filter out instruction-like responses (LLM meta-output)
        // Single words that are common LLM instruction leakage
        var instructionWords = new[] { "speak", "emote", "action", "response", "reply", "say", "do", "none", "null", "skip", "pass", "continue", "wait", "think", "act" };
        var trimmedLower = lower.Trim();
        if (instructionWords.Contains(trimmedLower))
        {
            return string.Empty;
        }

        // Filter out ALL CAPS single words (likely instructions)
        if (!cleaned.Contains(' ') && cleaned == cleaned.ToUpperInvariant() && cleaned.Length > 1)
        {
            return string.Empty;
        }

        // Filter out meta-commentary about turns, game state, or internal reasoning
        if (lower.Contains("this turn") || lower.Contains("next turn") ||
            lower.Contains("are not being") || lower.Contains("is not being") ||
            lower.Contains("will not be") || lower.Contains("cannot be") ||
            lower.Contains("not offered") || lower.Contains("not available") ||
            lower.Contains("no action") || lower.Contains("no response") ||
            lower.Contains("i choose") || lower.Contains("i decide") ||
            lower.Contains("i will") || lower.Contains("i would") ||
            lower.StartsWith("note:") || lower.StartsWith("action:") ||
            lower.StartsWith("observation:") || lower.StartsWith("thought:") ||
            lower.StartsWith("behaviors:") || lower.StartsWith("behavior:") ||
            lower.StartsWith("actions:") || lower.StartsWith("responses:") ||
            lower.StartsWith("options:") || lower.StartsWith("available:"))
        {
            return string.Empty;
        }

        return cleaned;
    }

    /// <summary>
    /// Truncate speech to a reasonable length (up to 3 sentences or 300 chars).
    /// Handles ellipsis (...) as a single punctuation, not 3 sentences.
    /// </summary>
    private static string TruncateSpeech(string text)
    {
        const int MaxChars = 300;
        const int MaxSentences = 3;

        if (text.Length <= MaxChars)
        {
            // Count sentences, but handle ellipsis (...) as a single mark
            var sentenceCount = 0;
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] is '.' or '!' or '?')
                {
                    // Skip additional dots in ellipsis (... or ..)
                    while (i + 1 < text.Length && text[i + 1] == '.')
                        i++;

                    // Only count as sentence end if followed by space+capital or end of string
                    var isEndOfText = i >= text.Length - 1;
                    var followedByNewSentence = i + 2 < text.Length &&
                        char.IsWhiteSpace(text[i + 1]) &&
                        char.IsUpper(text[i + 2]);

                    if (isEndOfText || followedByNewSentence)
                    {
                        sentenceCount++;
                        if (sentenceCount >= MaxSentences)
                        {
                            return text.Substring(0, i + 1).Trim();
                        }
                    }
                }
            }
            return text;
        }

        // Truncate at last sentence end before MaxChars, or at MaxChars
        var truncated = text.Substring(0, MaxChars);
        var lastSentenceEnd = truncated.LastIndexOfAny(new[] { '.', '!', '?' });
        if (lastSentenceEnd > MaxChars / 2)
        {
            return truncated.Substring(0, lastSentenceEnd + 1).Trim();
        }

        return truncated.Trim() + "...";
    }

    /// <summary>
    /// Convert first-person emotes to third-person.
    /// "I smile" → "smiles", "I look around" → "looks around"
    /// </summary>
    private static string FixFirstPersonEmote(string emote)
    {
        var match = FirstPersonPattern.Match(emote);
        if (!match.Success)
            return emote;

        var verb = match.Groups[1].Value;
        var rest = emote.Substring(match.Length).TrimStart();

        // Convert verb to third-person (simple -s/-es rule)
        var thirdPerson = verb.EndsWith("s", StringComparison.OrdinalIgnoreCase) ||
                          verb.EndsWith("x", StringComparison.OrdinalIgnoreCase) ||
                          verb.EndsWith("z", StringComparison.OrdinalIgnoreCase) ||
                          verb.EndsWith("ch", StringComparison.OrdinalIgnoreCase) ||
                          verb.EndsWith("sh", StringComparison.OrdinalIgnoreCase)
            ? verb + "es"
            : verb + "s";

        return string.IsNullOrEmpty(rest) ? thirdPerson : $"{thirdPerson} {rest}";
    }
}
