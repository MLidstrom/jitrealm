# Language guide: how the game writes about things

Every line a player reads follows these rules. The code that applies them is `Mud/Text/` (`Grammar`, `Names`, `MessageText`). Background and decisions: [plan_language_rules_2026-12-15.md](plan_language_rules_2026-12-15.md).

## How something is named

| Case | Form | Example |
|------|------|---------|
| A player | the name, no article | "Bert says: hello", "Bert arrives from the north." |
| A creature with a `ProperName` | the name, for everyone | "Lily says: hello", "Tom nods." |
| A creature as the subject, no proper name | "the" + kind, capital at the start of a line | "The goblin attacks you!" |
| A creature as the object | "the" + kind | "You attack the goblin!", "You give the coin to the shopkeeper." |
| First mention in a list or a description | "a" / "an" + kind | "You see: a cat, a farmer." |
| An item you hold or just named | "the" | "You remove the helm." |
| A quantity | number + plural, no article | "3 gold coins", "2 meat pies" |
| Places and people with a proper name | no article | "Millbrook", "Zerg" |

Every line that starts with a name or an article starts with a capital.

## Other rules

- "a" or "an" follows the sound: `an hour`, `a unicorn` (`Grammar.Indefinite`).
- Lists: "a cat, a farmer and a young woman" (`Grammar.JoinList`), no Oxford comma.
- The player is "you", in the present tense. Others are in the third person ("The farmer nods.").
- An emote is a third-person verb after the subject ("smiles warmly"), never "I".
- Speech is written `Name says: text`, without quotation marks.
- Possessive is always `'s`: `Tom's`, `Jess's`, `the farmer's`.
- No double articles ("a the") and no article before a name ("the Tom").
- Dialect in what an LLM NPC says ("a body") is allowed. These rules are about how the game itself names things.

## How to write it in code

Never build a name by hand from `Name` or `ShortDescription`. Use:

```csharp
Names.For(obj, NameStyle.Definite)                       // "the goblin", "Lily", "Bert"
Names.For(obj, NameStyle.Indefinite)                     // "a goblin", "Lily"
Names.For(obj, NameStyle.Definite, null, sentenceStart: true)   // "The goblin"
Names.ForId(state, id, NameStyle.Definite)               // the same, from an id
Grammar.Capitalize(text)                                 // capital at the start of a line
```

A creature gets a proper name by overriding `ProperName` (`public override string? ProperName => "Lily";`). A message from one object to the players in a room goes through `MudMessage`; `MessageText.Render` names the speaker.

An item's `ShortDescription` already has its article and count ("a meat pie", "3 meat pies"), so a line like `You purchase {item.ShortDescription}` is right as it stands.

## The lint test

`LanguageLintTests` reads `Mud/` and `World/` and fails on patterns that are nearly always wrong:

- a text that starts with `{...ShortDescription}` or `{...GetObjectName(...)}`;
- a local `AddArticle`, `Capitalised` or `StripArticle` outside `Mud/Text/`;
- a `says:` built by hand outside the places that own it (`MessageText`, the formatters, `RoomEvent`).

A deliberate exception takes the comment `// language-lint: ok` on the same line.
