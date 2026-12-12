using System;
using System.Collections.Generic;
using JitRealm.Mud;
using JitRealm.Mud.AI;

/// <summary>Reaction instructions that characters with a voice of their own share.</summary>
public abstract partial class LivingBase
{
    /// <summary>
    /// What a character answers about a subject: it is used when one of the words is in the speech.
    /// </summary>
    protected readonly record struct SpeechTopic(string[] Words, string Instruction);

    /// <summary>
    /// The wording of a character's reactions. The first matching topic wins for speech.
    /// </summary>
    protected sealed record CharacterReactions(
        IReadOnlyList<SpeechTopic> Topics,
        string QuestionHint,
        string ConversationHint,
        string ArrivalInstruction,
        string ItemDroppedHint,
        string ItemGivenHint);

    /// <summary>
    /// Instructions for speech, arrivals and items, in the character's own words.
    /// Returns null for any other event, so the caller can use the default:
    /// <c>return CharacterReaction(e, Reactions) ?? base.GetLlmReactionInstructions(e);</c>
    /// </summary>
    protected static string? CharacterReaction(RoomEvent @event, CharacterReactions reactions)
    {
        switch (@event.Type)
        {
            case RoomEventType.Speech:
                var speech = @event.Message ?? "";
                foreach (var topic in reactions.Topics)
                {
                    if (MentionsAny(speech, topic.Words))
                        return topic.Instruction;
                }

                if (LooksLikeQuestion(speech))
                {
                    return $"QUESTION: \"{@event.Message}\" - You MUST ANSWER this question directly! " +
                           $"Reply with SPEECH in quotes. {reactions.QuestionHint}";
                }

                return $"Someone said: \"{@event.Message}\" - Reply with SPEECH in quotes. {reactions.ConversationHint}";

            case RoomEventType.Arrival:
                return reactions.ArrivalInstruction;

            case RoomEventType.ItemDropped:
                return $"Someone dropped something: {ItemNameOf(@event)}. {reactions.ItemDroppedHint}";

            case RoomEventType.ItemGiven:
                return $"Someone gave you: {ItemNameOf(@event)}! {reactions.ItemGivenHint}";

            default:
                return null;
        }
    }

    /// <summary>
    /// A topic that makes the character answer in speech.
    /// </summary>
    protected static SpeechTopic Topic(string instruction, params string[] words) =>
        new(words, $"IMPORTANT: {instruction}");

    private static string ItemNameOf(RoomEvent @event) => @event.Message ?? "an item";
}
