"""What the bot may do as a wizard: build rooms and objects from inside the game.

The model writes world code itself. The server compiles it in its sandbox. Here the bot is held
to building commands, and to changing only files that it has made.
"""
import re

TARGET = re.compile(r"^(Rooms|Items|npcs)/[a-z][a-z0-9_]{1,30}\.cs$")
NAME = r"[a-z][a-z0-9_]{1,30}"
WAY = r"(north|south|east|west|northeast|northwest|southeast|southwest|up|down)"

# Building and looking only. No patch, destruct, zap, force, ban, shutdown, save or load.
COMMANDS = [
    re.compile(rf"^dig {WAY} {NAME}( outdoor)?( --oneway)?$"),
    re.compile(rf"^create (room|item|weapon|armor|npc|monster) {NAME}( outdoor| llm)?$"),
    re.compile(rf"^link {WAY} Rooms/{NAME}\.cs( --oneway)?( --hidden)?$"),
    re.compile(rf"^unlink {WAY}( --both)?$"),
    re.compile(rf"^clone Items/{NAME}\.cs to me$"),
    re.compile(r"^(cat|ls|reload|where|goto)( [A-Za-z0-9_./#-]+)?$"),
]

PROMPT = """

You are a wizard: you can build the world while you walk in it.

Building commands:
- dig <direction> <new_room_id> outdoor   creates a room from where you stand, with exits both ways. Leave out
  "outdoor" for a room under a roof. Ids are lower case with underscores. You can only dig in a direction
  where the room has no exit yet; check the exits of the room you stand in first.
- Then walk there, and give the room its text with "write".
- write Rooms/<id>.cs   (put the whole file in "content") replaces a file you made, or creates a new one.
- create item <id>      makes an item from a template (or write Items/<id>.cs yourself).
- cat <file>            shows a file. Look before you rewrite, and keep every exit that is there.
- clone Items/<id>.cs to me   makes a real copy of an item you wrote and puts it in your inventory. Then
  "give <item> to <player>" hands it over.
- link <direction> Rooms/<id>.cs, unlink <direction>
- reload Items/<id>.cs  compiles a file and shows the errors.
- done                  when the goal is reached. Check your work first by walking through it and looking.

You can only write files in Rooms/, Items/ and npcs/ that did not exist before you made them. To connect
an existing room, use dig or link.

A room file looks like this. Class names are the id in PascalCase. Texts are English.

using System.Collections.Generic;
using JitRealm.Mud;

public sealed class OldPier : OutdoorRoomBase, ISpawner
{
    protected override string GetDefaultName() => "An Old Pier";
    protected override string GetDefaultDescription() => "Grey planks reach out over the water.";
    public override IReadOnlyList<string> Aliases => new[] { "pier" };
    public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
    {
        ["planks"] = "Salt has silvered them.",
    };
    public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
    {
        ["west"] = "Rooms/shore.cs",
    };
    public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int> { ["Items/cork_float.cs"] = 1 };
    public void Respawn(IMudContext ctx) { }
}

Leave out ", ISpawner", Spawns and Respawn when nothing lies there. An item file:

namespace JitRealm.World.Items;
using System.Collections.Generic;
using JitRealm.World.Std;

public sealed class CorkFloat : ItemBase
{
    protected override string GetDefaultName() => "cork float";
    protected override string GetDefaultShortDescription() => "a cork float";
    protected override string GetDefaultDescription() => "A cork float from a fishing net.";
    public override IReadOnlyList<string> Aliases => new[] { "float", "cork float" };
    protected override int GetDefaultWeight() => 1;
    protected override int GetDefaultValue() => 1;
}

Do not use // comments. Make details for the things your descriptions mention. For "write", answer:
{"thought": "...", "command": "write Rooms/old_pier.cs", "content": "the whole file", "note": ""}"""

PLAIN = str.maketrans({"‘": "'", "’": "'", "“": '\\"', "”": '\\"',
                       "–": "-", "—": "-", "…": "..."})


def check_command(command):
    """The building command if the bot may send it, else None."""
    command = " ".join(str(command or "").strip().splitlines()[0:1]).strip()
    if command == "done":
        return command
    words = command.split()
    if len(words) == 2 and words[0] == "write":
        return command if TARGET.match(words[1]) else None
    return command if any(pattern.match(command) for pattern in COMMANDS) else None


def made_by(command):
    """The file a dig or create command makes, or None."""
    words = command.split()
    if words[0] == "dig":
        return f"Rooms/{words[2]}.cs"
    if words[0] == "create":
        folder = {"room": "Rooms", "npc": "npcs", "monster": "npcs"}.get(words[1], "Items")
        return f"{folder}/{words[2]}.cs"
    return None


def source_lines(content):
    """The file as lines that survive being typed into the game."""
    lines = []
    for line in str(content or "").translate(PLAIN).splitlines():
        line = "".join(c for c in line if c.isprintable() or c == "\t").strip()
        if line:
            lines.append(line)
    return lines


def write_file(game, built, path, content, progress=None):
    """Type a file in with ledit. built holds the files the bot has made. Returns what happened."""
    lines = source_lines(content)
    if not lines or len(lines) > 200 or any(len(line) > 1500 for line in lines):
        return f"{path} was not written: give 1 to 200 lines in \"content\", none longer than 1500."

    shown = game.ask(f"ledit {path}", until=r"=== End of |File not found|Invalid path", limit=10)
    size = re.search(r"\((\d+) lines\)", shown)
    if size and path not in built:
        return f"{path} was already there before you came, so you may not rewrite it."
    old = int(size.group(1)) if size else 0

    done = r"Appended line \d+|Replaced line \d+|Deleted line \d+|Invalid|does not exist|Directory"
    for number, line in enumerate(lines, 1):
        where = str(number) if number <= old else "append"
        reply = game.ask(f"ledit {path} {where} {line}", until=done, limit=10)
        if not re.search(r"Appended line|Replaced line", reply):
            return f"Writing {path} stopped at line {number}: {reply[-200:]}"
        if progress:
            progress(number, len(lines))
    for number in range(old, len(lines), -1):
        game.ask(f"ledit {path} -{number}", until=done, limit=10)

    built.add(path)
    return f"Wrote {path} ({len(lines)} lines)."
