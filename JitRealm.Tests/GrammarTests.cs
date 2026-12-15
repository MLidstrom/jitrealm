using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

public sealed class GrammarTests
{
    [Theory]
    [InlineData("young woman", "a young woman")]
    [InlineData("farmer", "a farmer")]
    [InlineData("apple", "an apple")]
    [InlineData("iron helmet", "an iron helmet")]
    [InlineData("Orc", "an Orc")]
    // vowel letter, consonant sound
    [InlineData("unicorn", "a unicorn")]
    [InlineData("uniform", "a uniform")]
    [InlineData("user", "a user")]
    [InlineData("useful rope", "a useful rope")]
    [InlineData("one-eyed giant", "a one-eyed giant")]
    [InlineData("European merchant", "a European merchant")]
    [InlineData("ewe", "a ewe")]
    // vowel letter, vowel sound
    [InlineData("umbrella", "an umbrella")]
    [InlineData("uninvited guest", "an uninvited guest")]
    [InlineData("unimportant clerk", "an unimportant clerk")]
    [InlineData("uncle", "an uncle")]
    // silent h
    [InlineData("hour glass", "an hour glass")]
    [InlineData("honest man", "an honest man")]
    [InlineData("heir", "an heir")]
    [InlineData("horse", "a horse")]
    [InlineData("hero", "a hero")]
    // already done or not applicable
    [InlineData("a cat", "a cat")]
    [InlineData("an owl", "an owl")]
    [InlineData("the goblin", "the goblin")]
    [InlineData("3 gold coins", "3 gold coins")]
    [InlineData("", "")]
    public void IndefiniteChoosesByTheSoundAndLeavesFinishedTextAlone(string input, string expected) =>
        Assert.Equal(expected, Grammar.Indefinite(input));

    [Theory]
    [InlineData("young woman", "the young woman")]
    [InlineData("a young woman", "the young woman")]
    [InlineData("an owl", "the owl")]
    [InlineData("the goblin", "the goblin")]
    [InlineData("The goblin", "The goblin")]
    [InlineData("3 gold coins", "3 gold coins")]
    [InlineData("", "")]
    public void DefiniteTurnsAnythingIntoTheForm(string input, string expected) =>
        Assert.Equal(expected, Grammar.Definite(input));

    [Theory]
    [InlineData("a young woman", "young woman")]
    [InlineData("An owl", "owl")]
    [InlineData("the goblin", "goblin")]
    [InlineData("goblin", "goblin")]
    [InlineData("anvil", "anvil")]      // starts with "an" but is not the article
    [InlineData("apple", "apple")]
    [InlineData("theft", "theft")]
    public void StripArticleOnlyRemovesTheWholeWord(string input, string expected) =>
        Assert.Equal(expected, Grammar.StripArticle(input));

    [Theory]
    [InlineData("a young woman says", "A young woman says")]
    [InlineData("The farmer", "The farmer")]
    [InlineData("(sitting by the fire)", "(Sitting by the fire)")]
    [InlineData("\"hello", "\"Hello")]
    [InlineData("3 coins", "3 coins")]
    [InlineData("élan", "Élan")]
    [InlineData("", "")]
    [InlineData("...", "...")]
    public void CapitalizeChangesTheFirstLetterOnly(string input, string expected) =>
        Assert.Equal(expected, Grammar.Capitalize(input));

    [Theory]
    [InlineData("Tom", "Tom's")]
    [InlineData("Jess", "Jess's")]
    [InlineData("the farmer", "the farmer's")]
    [InlineData("", "")]
    public void PossessiveAlwaysAddsApostropheS(string input, string expected) =>
        Assert.Equal(expected, Grammar.Possessive(input));

    [Fact]
    public void ListsUseCommasAndAndWithoutAnOxfordComma()
    {
        Assert.Equal("", Grammar.JoinList(Array.Empty<string>()));
        Assert.Equal("a cat", Grammar.JoinList(new[] { "a cat" }));
        Assert.Equal("a cat and a farmer", Grammar.JoinList(new[] { "a cat", "a farmer" }));
        Assert.Equal("a cat, a farmer and a young woman", Grammar.JoinList(new[] { "a cat", "a farmer", "a young woman" }));
    }

    [Theory]
    [InlineData("potion", "potions")]
    [InlineData("red potion", "red potions")]
    [InlineData("young woman", "young women")]
    [InlineData("grey wolf", "grey wolves")]
    [InlineData("bottle of milk", "bottles of milk")]
    [InlineData("loaf of bread", "loaves of bread")]
    [InlineData("box", "boxes")]
    [InlineData("torch", "torches")]
    [InlineData("berry", "berries")]
    [InlineData("key", "keys")]
    [InlineData("knife", "knives")]
    [InlineData("sheep", "sheep")]
    [InlineData("hero", "heroes")]
    [InlineData("photo", "photos")]
    [InlineData("Woman", "Women")]
    [InlineData("", "")]
    public void PluralizeFollowsTheHeadNoun(string input, string expected) =>
        Assert.Equal(expected, Grammar.Pluralize(input));

    [Fact]
    public void PluralOnlyChangesTheWordWhenThereIsNotExactlyOne()
    {
        Assert.Equal("coin", Grammar.Plural("coin", 1));
        Assert.Equal("coins", Grammar.Plural("coin", 2));
        Assert.Equal("coins", Grammar.Plural("coin", 0));
    }

    [Theory]
    [InlineData("say", "says")]
    [InlineData("go", "goes")]
    [InlineData("carry", "carries")]
    [InlineData("watch", "watches")]
    [InlineData("pass", "passes")]
    [InlineData("play", "plays")]
    [InlineData("have", "has")]
    [InlineData("hum", "hums")]
    public void ThirdPersonFollowsTheUsualRules(string verb, string expected) =>
        Assert.Equal(expected, Grammar.ThirdPerson(verb));

    [Fact]
    public void VerbAgreesWithOneOrSeveralSubjects()
    {
        Assert.Equal("says", Grammar.Verb("say", plural: false));
        Assert.Equal("say", Grammar.Verb("say", plural: true));
    }

    [Fact]
    public void ItemFormatterStillGivesTheSameAnswersThroughGrammar()
    {
        Assert.Equal("a unicorn", ItemFormatter.WithArticle("unicorn"));
        Assert.Equal("potions", ItemFormatter.Pluralize("potion"));
        Assert.Equal("2 apples, a cat, an owl", ItemFormatter.FormatGroupedList(new[] { "cat", "apple", "owl", "apple" }));
    }
}
