using System.Collections.Generic;
using System.Threading.Tasks;
using JitRealm.Mud;

/// <summary>
/// Millbrook Village Square - the central hub connecting all village locations.
/// Features a well, benches, and a waterwheel by the millstream.
/// </summary>
public sealed class VillageSquare : OutdoorRoomBase, ISpawner, IHasCommands, IHasRoomDesign
{

    // The room as drawn in the room editor (tools/RoomEditor). North is up
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "....,,,N,,,L`..",
        "....,,,,,,,.`..",
        "..p,,,,,,,..`..",
        ",,,,,l,,,,,p`,,",
        ",,,,,,,,,,,,`,,",
        ",,,,,,BB,,,,`,,",
        ",,,,,,,,s,c,`,,",
        "W,,,,,,w,,,,,,E",
        ",,,,,,d,,,,,`,,",
        ",,,,,,aa,,,,`,,",
        ",,,,,v,,,,@,`,,",
        ",,,,l,,,,,l,`,b",
        ",,,,,,,,,,,,`,b",
        "....,,,,,,,.`..",
        "...S,,,U,,,.`..",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        [','] = "floor_cobble",
        ['.'] = "floor_grass",
        ['B'] = "bench",
        ['`'] = "floor_water",
        ['a'] = "bench",
        ['b'] = "barrel",
        ['l'] = "lantern_post",
        ['p'] = "plant",
        ['s'] = "signpost",
        ['w'] = "well",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>
    {
        ['E'] = "east",
        ['L'] = "northeast",
        ['N'] = "north",
        ['S'] = "southwest",
        ['U'] = "south",
        ['W'] = "west",
    };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
        ['c'] = "npcs/cat.cs",
        ['d'] = "Items/bucket.cs",
        ['v'] = "npcs/villager_tom.cs",
    };

    public IReadOnlyDictionary<char, string> FloorMaterials => new Dictionary<char, string>
    {
        ['a'] = "floor_cobble",
        ['b'] = "floor_grass",
        ['c'] = "floor_water",
    };

    public IReadOnlyList<string> FloorPaint => new[]
    {
        "bbbbaaaaaaabcbb",
        "bbbbaaaaaaabcbb",
        "bbaaaaaaaabbcbb",
        "aaaaaaaaaaaacaa",
        "aaaaaaaaaaaacaa",
        "aaaaaaaaaaaacaa",
        "aaaaaaaaaaaacaa",
        "aaaaaaaaaaaaaaa",
        "aaaaaaaaaaaacaa",
        "aaaaaaaaaaaacaa",
        "aaaaaaaaaaaacaa",
        "aaaaaaaaaaaacaa",
        "aaaaaaaaaaaacaa",
        "bbbbaaaaaaabcbb",
        "bbbbaaaaaaabcbb",
    };

    public IReadOnlyList<(int X, int Y, string Side, string Near, string Far, string Opening)> Walls => new[]
    {
        (0, 0, "n", "wall_stone", "wall_stone", ""),
        (0, 0, "w", "wall_stone", "wall_stone", ""),
        (1, 0, "n", "wall_stone", "wall_stone", ""),
        (2, 0, "n", "wall_stone", "wall_stone", ""),
        (3, 0, "n", "wall_stone", "wall_stone", ""),
        (4, 0, "n", "wall_stone", "wall_stone", ""),
        (5, 0, "n", "wall_stone", "wall_stone", ""),
        (6, 0, "n", "wall_stone", "wall_stone", ""),
        (7, 0, "n", "wall_stone", "wall_stone", "door"),
        (8, 0, "n", "wall_stone", "wall_stone", ""),
        (9, 0, "n", "wall_stone", "wall_stone", ""),
        (10, 0, "n", "wall_stone", "wall_stone", ""),
        (11, 0, "n", "wall_stone", "wall_stone", "door"),
        (12, 0, "n", "wall_stone", "wall_stone", ""),
        (13, 0, "n", "wall_stone", "wall_stone", ""),
        (14, 0, "n", "wall_stone", "wall_stone", ""),
        (15, 0, "w", "wall_stone", "wall_stone", ""),
        (0, 1, "w", "wall_stone", "wall_stone", ""),
        (15, 1, "w", "wall_stone", "wall_stone", ""),
        (0, 2, "w", "wall_stone", "wall_stone", ""),
        (15, 2, "w", "wall_stone", "wall_stone", ""),
        (0, 3, "w", "wall_stone", "wall_stone", ""),
        (15, 3, "w", "wall_stone", "wall_stone", ""),
        (0, 4, "w", "wall_stone", "wall_stone", ""),
        (15, 4, "w", "wall_stone", "wall_stone", ""),
        (0, 5, "w", "wall_stone", "wall_stone", ""),
        (15, 5, "w", "wall_stone", "wall_stone", ""),
        (0, 6, "w", "wall_stone", "wall_stone", ""),
        (15, 6, "w", "wall_stone", "wall_stone", ""),
        (0, 7, "w", "wall_stone", "wall_stone", "door"),
        (15, 7, "w", "wall_stone", "wall_stone", "door"),
        (0, 8, "w", "wall_stone", "wall_stone", ""),
        (15, 8, "w", "wall_stone", "wall_stone", ""),
        (0, 9, "w", "wall_stone", "wall_stone", ""),
        (15, 9, "w", "wall_stone", "wall_stone", ""),
        (0, 10, "w", "wall_stone", "wall_stone", ""),
        (15, 10, "w", "wall_stone", "wall_stone", ""),
        (0, 11, "w", "wall_stone", "wall_stone", ""),
        (15, 11, "w", "wall_stone", "wall_stone", ""),
        (0, 12, "w", "wall_stone", "wall_stone", ""),
        (15, 12, "w", "wall_stone", "wall_stone", ""),
        (0, 13, "w", "wall_stone", "wall_stone", ""),
        (15, 13, "w", "wall_stone", "wall_stone", ""),
        (0, 14, "w", "wall_stone", "wall_stone", ""),
        (15, 14, "w", "wall_stone", "wall_stone", ""),
        (0, 15, "n", "wall_stone", "wall_stone", ""),
        (1, 15, "n", "wall_stone", "wall_stone", ""),
        (2, 15, "n", "wall_stone", "wall_stone", ""),
        (3, 15, "n", "wall_stone", "wall_stone", "door"),
        (4, 15, "n", "wall_stone", "wall_stone", ""),
        (5, 15, "n", "wall_stone", "wall_stone", ""),
        (6, 15, "n", "wall_stone", "wall_stone", ""),
        (7, 15, "n", "wall_stone", "wall_stone", "door"),
        (8, 15, "n", "wall_stone", "wall_stone", ""),
        (9, 15, "n", "wall_stone", "wall_stone", ""),
        (10, 15, "n", "wall_stone", "wall_stone", ""),
        (11, 15, "n", "wall_stone", "wall_stone", ""),
        (12, 15, "n", "wall_stone", "wall_stone", ""),
        (13, 15, "n", "wall_stone", "wall_stone", ""),
        (14, 15, "n", "wall_stone", "wall_stone", ""),
    };

    protected override string GetDefaultName() => "Millbrook Village Square";

    /// <summary>
    /// Room aliases for location matching in NPC plans.
    /// </summary>
    public override IReadOnlyList<string> Aliases => new[] { "square", "village", "villagers", "plaza", "millbrook", "well", "water" };

    private bool Peaceful => Ctx?.World.AdventureEnabled == false;

    protected override string GetDefaultDescription() =>
        "A cobblestone square at the heart of Millbrook village. A weathered stone well " +
        "sits in the center, surrounded by wooden benches where villagers gather to gossip. " +
        "The gentle sound of the nearby millstream mingles with creaking shop signs. An old " +
        "waterwheel turns lazily where the brook passes under a small stone bridge to the east. " +
        (Peaceful ? "A notice board stands by the well." : "A notice board by the well is thick with bounties.");

    public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
    {
        ["north"] = "Rooms/start.cs",
        ["east"] = "Rooms/shop.cs",
        ["south"] = "Rooms/tavern.cs",
        ["west"] = "Rooms/post_office.cs",
        ["southwest"] = "Rooms/blacksmith.cs",
        ["northeast"] = "Rooms/library.cs",
    };

    public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
    {
        ["bench"] = "A wooden bench by the well, its seat smooth from years of gossip.",
        // What the scene calls the things in the room
        ["barrel"] = "A rain barrel by the corner of the square, its hoops brown with rust. A leaf turns slowly on the water.",
        ["lantern post"] = "An iron post with a glass lantern on top. Someone trims the wick with care.",
        ["plant"] = "A clump of green that has found room between the stones and the wall.",
        ["well"] = "An old stone well with a wooden bucket on a rusty chain. The water looks " +
                   "clear and cold. Generations of villagers have drawn water from this well.",
        // What the scene calls the board
        ["signpost"] = Peaceful
            ? "Old scraps of parchment, faded by sun and rain. Nothing on them is still wanted."
            : "Scraps of parchment offering coin for dangerous work. Type 'quest' to read them.",
        ["notice board"] = Peaceful
            ? "Old scraps of parchment, faded by sun and rain. Nothing on them is still wanted."
            : "Scraps of parchment offering coin for dangerous work. Type 'quest' to read them.",
        ["benches"] = "Worn wooden benches where villagers gather to gossip and rest their feet. " +
                      "The wood is smooth from years of use.",
        ["waterwheel"] = "The old waterwheel creaks rhythmically as the millstream turns it. " +
                         "It's been here longer than anyone can remember, powering the village mill.",
        ["bridge"] = "A small stone bridge arches over the millstream. The water below is crystal " +
                     "clear, and you can see small fish darting between the stones.",
        ["millstream"] = "A gentle brook that flows through the village, providing water for the " +
                         "mill and a soothing backdrop of burbling water.",
        ["signs"] = "Colorful signs point to the various establishments: a sleepy dragon for the " +
                    "tavern, an anvil for the smithy, a quill for the post office, a coin purse " +
                    "for the general store, and an open book for the library.",
        ["cobblestones"] = "Worn cobblestones, polished smooth by countless feet over the years. " +
                           "Some are cracked with age, and grass grows between them in places.",
    };

    /// <summary>
    /// NPCs and items that spawn in the square.
    /// </summary>
    public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int>
    {
        ["npcs/cat.cs"] = 1,
        ["npcs/villager_tom.cs"] = 1,
        ["Items/bucket.cs"] = 1,
    };

    public void Respawn(IMudContext ctx)
    {
        // Called by driver to replenish spawns
    }

    // IHasCommands implementation - draw water from the well
    public IReadOnlyList<LocalCommandInfo> LocalCommands => new LocalCommandInfo[]
    {
        new("draw", new[] { "fill" }, "draw water", "Draw water from the well into a bucket"),
    };

    public Task HandleLocalCommandAsync(string command, string[] args, string playerId, IMudContext ctx)
    {
        switch (command)
        {
            case "draw":
            case "fill":
                HandleDrawWater(playerId, ctx);
                break;
        }
        return Task.CompletedTask;
    }

    private void HandleDrawWater(string playerId, IMudContext ctx)
    {
        // Find a bucket in the player's inventory
        var bucketId = ctx.FindItem("bucket", playerId);
        if (bucketId is null)
        {
            ctx.Tell(playerId, "You need to be holding a bucket to draw water from the well.");
            return;
        }

        // Check that it can be filled
        var bucket = ctx.World.GetObject<IFillable>(bucketId);
        if (bucket is null)
        {
            ctx.Tell(playerId, "You need a bucket to draw water.");
            return;
        }

        // Check if already full
        if (bucket.IsFull)
        {
            ctx.Tell(playerId, "The bucket is already full of water.");
            return;
        }

        // Fill the bucket
        bucket.Fill();
        ctx.Act(playerId, "$N $vdraw water from the well.",
            own: "$N $vlower the bucket into the well and $vdraw up cool, clear water.");
    }
}
