using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// Which room an NPC means by a location name, and which plan steps a room completes.
/// </summary>
public sealed class NpcPlaceTests
{
    private sealed class Place(string name, params string[] aliases) : RoomBase
    {
        protected override string GetDefaultName() => name;
        protected override string GetDefaultDescription() => "";
        public override IReadOnlyList<string> Aliases => aliases;
        public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>();
    }

    [Fact]
    public void TheSmithyBeatsItsStockroom()
    {
        var smithy = new Place("Millbrook Smithy", "blacksmith", "forge");
        var stockroom = new Place("Smithy Stockroom");

        Assert.True(
            LivingBase.LocationScore(smithy, "Rooms/blacksmith.cs", "blacksmith") >
            LivingBase.LocationScore(stockroom, "Rooms/blacksmith_storage.cs", "blacksmith"));
    }

    [Theory]
    [InlineData("play lute in the village square", false)]
    [InlineData("listen to the dinner talk", false)] // "inn" inside another word
    [InlineData("visit inn to listen to music", true)]
    [InlineData("go to the Sleepy Dragon Inn", true)]
    public void AStepIsAboutARoomOnlyWhenItNamesIt(string step, bool expected)
    {
        var inn = new Place("The Sleepy Dragon Inn", "tavern", "inn");

        Assert.Equal(expected, LivingBase.StepMatchesRoom(step, inn));
    }
}
