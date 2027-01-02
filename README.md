# JitRealm

A multi-user text game (MUD) in **C# / .NET 11** inspired by **lpMUD**: world objects are **C# source files**
that are compiled and loaded **at runtime**, and can be **unloaded/reloaded** without restarting the server.
It is played in the browser, where the rooms are also drawn as an isometric scene, or over SSH. The villagers
of Millbrook can answer through a language model and remember the players they have talked with.

## Features

- **World-as-code**: `.cs` files under `World/` are objects in the world
- **Dynamic load/unload**: compile and load objects on demand (Roslyn)
- **Collectible load contexts**: best-effort unload via `AssemblyLoadContext(isCollectible: true)`
- **Hot reload**: edit a world file, then `reload <blueprintId>`
- **Blueprint/instance model** (v0.2): clone blueprints to create unique instances with state
- **Driver hooks** (v0.3): IOnEnter, IOnLeave, IHeartbeat, IResettable, IOnReload
- **Messaging** (v0.3): Tell, Say, Emote via IMudContext
- **Callouts** (v0.4): CallOut, Every, CancelCallOut for scheduled method calls
- **Persistence** (v0.5): Save/load world state to JSON, auto-save on shutdown, auto-load on startup
- **Multi-user** (v0.6): Multiple concurrent players, sessions; telnet server (off by default); built-in SSH server (password, public key, post-quantum key exchange where the system supports it)
- **Web client**: play in the browser, on desktop or phone, installable as an app; rooms with a floor plan are drawn as an isometric scene that everyone in the room shares (see below)
- **Security** (v0.7): Sandboxed world code with blocked dangerous APIs, execution timeouts
- **Living objects** (v0.8): ILiving interface, HP/damage/heal system, World/std/living.cs base class
- **Player as world object** (v0.9): IPlayer interface, cloneable player blueprints, level/XP system
- **Items & Inventory** (v0.10): IItem/ICarryable interfaces, get/drop/inventory commands, weight limits
- **Equipment System** (v0.11): IEquippable/IWeapon/IArmor interfaces, equip/unequip commands, stat bonuses
- **Combat System** (v0.12): ICombatant interface, kill/flee/consider commands, automatic combat rounds
- **NPCs & AI** (v0.13): MonsterBase/NPCBase classes, ISpawner interface, aggressive monsters, friendly NPCs
- **Mudlib Polish** (v0.14): Command registry, social commands (shout/whisper/emotes), help system, RoomBase class
- **Configuration** (v0.15): appsettings.json for driver settings (port, paths, combat, security, player defaults)
- **Player Accounts** (v0.16): Login with an email address, accounts created in the web client and confirmed by mail, forgotten password; PBKDF2-SHA256 passwords (new passwords 8-128 characters), persistent player data (state, inventory, equipment, location)
- **Wizard Tools** (v0.17): Filesystem navigation (pwd, ls, cd, cat, more, edit), teleportation (goto), wizard homes, performance diagnostics (perf)
- **Unified Commands** (v0.18): All commands use single CommandRegistry system, consistent behavior between console and telnet modes
- **LLM-Powered NPCs**: seven villagers (Tom, Lily, Bertram, Barnaby, Greta, Cornelius and Maren) talk and act through a model in Ollama, local or cloud, and react to what happens in the room; an OpenAI-compatible server can be used for chat instead
- **Persistent NPC Goals + Memory**: optional, in PostgreSQL: goals, a history of the last days, memories found by meaning (pgvector), a permanent text about each player an NPC has talked with, and a shared world knowledge base
- **Rich Terminal Output**: ANSI colors via Spectre.Console, toggleable per-session with `colors on|off`
- **Command History**: Up/down arrows navigate command history, with full line editing (left/right, home/end, Ctrl+K/U)
- **Item Aliases**: Items can be referenced by multiple names (e.g., "sword", "blade", "weapon")
- **Object Details**: All livings (players, NPCs, monsters) and items support "look at X" with descriptions and HP
- **Command Shortcuts**: `l` for look, `n/s/e/w/u/d` for directions
- **Local Commands**: Context-sensitive commands from rooms/items (e.g., `buy`/`sell` in shops)
- **Coin System**: Stackable coin objects (GC/SC/CC) with auto-merge, shop transactions, `exchange` command
- **Adventure**: bounties, loot, spells that follow the time of day and the weather, weapons that earn a name from what they kill, village rumours that grow as they are retold (and reach the LLM NPCs), and the Whisperwood area north of the meadow

## Requirements

- .NET SDK **11.0+**
- For the web client: **Node.js** (CI uses 22), to build it
- For NPCs that talk through a model (optional): [Ollama](https://ollama.com), or an OpenAI-compatible server for the chat
- For NPC memory and goals (optional): **PostgreSQL**, with **pgvector** for searching by meaning ([on Windows](docs/PGVECTOR_WINDOWS.md))

The game runs without the optional parts; the NPCs then do not talk through a model, or do not remember.

## Platforms

JitRealm runs on **Windows**, **Linux**, and **macOS** — anywhere .NET 11 runs.

```bash
# Build for current platform
dotnet build

# Publish self-contained for specific platforms
dotnet publish -c Release -r win-x64 --self-contained
dotnet publish -c Release -r linux-x64 --self-contained
dotnet publish -c Release -r osx-x64 --self-contained
dotnet publish -c Release -r osx-arm64 --self-contained  # Apple Silicon
```

## Run

```bash
dotnet restore
dotnet run                        # Single-player console mode
dotnet run -- --server            # Multi-player server (port 4000)
dotnet run -- --server --port 23  # Custom port
```

### Single-Player Console Options

```bash
dotnet run                                    # Interactive login prompt
dotnet run -- --player mats                   # Auto-login as player "mats"
dotnet run -- --player mats --password secret # Auto-login with password
dotnet run -- -u mats -pw secret              # Short form
```

| Option | Short | Description |
|--------|-------|-------------|
| `--player <name>` | `-u` | Auto-login with specified player name |
| `--password <pw>` | `-pw` | Password for auto-login (skips prompt) |

### Multi-Player Server Options

```bash
dotnet run -- --web                           # Web client on http://localhost:8080
dotnet run -- --web --web-port 9000           # Custom port
dotnet run -- --server                        # Without the web client; needs Ssh.Enabled=true
```

| Option | Short | Description |
|--------|-------|-------------|
| `--server` | `-s` | Enable multi-player server mode (SSH and telnet, each only if enabled) |
| `--port <num>` | `-p` | Telnet port, when telnet is enabled (default: 4000) |
| `--bind <address>` | `-b` | Address telnet listens on (default: `127.0.0.1`, this machine only; `any` for all interfaces) |
| `--set-password <player>` | | Change a player's password (asks for it without echo; stop the server first) |
| `--set-email <player> <address>` | | Give a player an email address without a mail to confirm it (stop the server first) |
| `--forget-player <player>` | | Erase a player from the NPC histories and summaries and exit (stop the server first) |
| `--web` | | Start the server with the web client |
| `--web-port <num>` | | Port of the web client (default: 8080) |
| `--seed-kb` | | Load `World/data/kb_seed.txt` into the NPCs' knowledge base (needs the memory database) |
| `--backfill-embeddings` | | Embed memories and knowledge stored without an embedding |

Players connect with the web client or over SSH (both below). The server refuses to start when neither is on. Both listen on `127.0.0.1` by default, so only this machine can connect.

**Telnet is off**, because it is not encrypted: passwords would be sent in clear text. `Server.TelnetEnabled=true` turns it on for local tools such as the bot below (`telnet localhost 4000`). To open it to other machines as well, set `Server.AllowPlaintextRemote` to `true` and use `--bind any` (or a specific address); without the setting the server does not start.

### Web client

The browser client needs Node.js (CI uses 22) to build once, and after each update of `web/`:

```bash
cd web
npm ci
npm run build
cd ..
dotnet run -- --web               # Server with the web client on http://localhost:8080
```

`"Web": { "Enabled": true }` in `appsettings.json` does the same as `--web`. It listens on `127.0.0.1`; for players on other machines put it behind a reverse proxy with TLS or give it a certificate ([SECURITY.md](SECURITY.md)). A player is in once: the newest browser takes over from an older one.

The interface and the game text are in English. The interface's texts also exist in Swedish (`web/src/lib/i18n/sv.ts`), but there is no way to choose a language yet. Dark Blue is the default theme, and Daylight, Dusk and High contrast can be chosen.

#### Accounts and mail

A new player gives an email address, a name and a password in the web client, and the account is created when the link in the mail is used. The address is what one logs in with, in the web client and over SSH; the name is what others see. There is one player per address. **Forgot your password?** on the start page mails a link for choosing a new one. The **Account** page changes the address and deletes the account.

Out of the box no mail is sent: each one is written to a file in `outbox/`, so you can open the link yourself. That only works for a server used from its own machine. A server that others can reach (`Web.BehindProxy`, or `Web.BindAddress` other than this machine) takes no new players until it can send mail through a mail service:

```json
"Email": {
  "Delivery": "smtp",
  "Host": "smtp.example.com",
  "Port": 2587,
  "UserName": "...",
  "From": "game@example.com",
  "SiteUrl": "https://play.example.com"
}
```

The password goes in the environment variable `JITREALM_Email__Password`. The connection must offer STARTTLS. `SiteUrl` is where the links in the mail lead. The server does not start with half of this set.

A player from before email addresses logs in with the name once more, gives an address and uses the link mailed to it. On a server that cannot send mail they keep using the name. The single-player console always uses names.

#### A peaceful game

The adventure layer (combat, monsters, weapons and armor, levels, bounties and spells) is switched off in the repository's `appsettings.json` (`Game.AdventureLayer: false`), so the server starts as a social game: nobody can attack, monsters and arms do not appear, and no level or HP is shown. Set it to `true` and restart to play with it; rooms then spawn monsters and arms again. What is said about fighting elsewhere in this file holds with the layer on.

#### The graphical scene

A room with a floor plan is drawn as an isometric scene above the text. Walls, floors, furniture and people are painted pictures; a tile without one is drawn as a plain shape. The light of torches, fireplaces and lanterns flickers, unless the browser asks for reduced motion.

- Click or tap the floor for a menu with **Walk here** and **Sit down**, which walks there and sits down on the ground. Click a door in a wall for a menu with **Examine** and **Go through**, which walks to it and leaves through it; a window has **Examine**. A way out with no door, such as a path outdoors, is a marked square: its menu has **Go through** as well.
- Click a person or a thing for a menu: **Examine** sends `look at ...`. A thing also has **Walk here**, which walks there. Someone else has **Talk** and **Give**, which fill in `tell` and `give` for you to finish, and **Attack** where the game's rules allow an attack. Every piece of furniture in the shipped rooms has a description.
- Chairs and benches have **Sit down**. You sit facing the way you came from, and get up by yourself when you walk on.
- Every player and villager has a look of their own: build, face, hair and clothes. Choose yours with **Change appearance** in the Actions menu. Clothes bought in the General Store show on whoever wears them; hats exist only as things to buy.
- The arrow keys walk one step at a time, or on for as long as they are held: up is north. From a door they take you out through it. While you write or go through a list the arrows do what they usually do.
- `Q` and `E` turn your figure when you are not writing. Whoever comes in through a door faces away from it.
- What stands in front of you, such as a wall, a door or a tree, fades so that you can be seen.
- What is said in the room shows as a speech bubble and stays in the text.
- Outdoors the scene follows the sky: it darkens at night, and rain and fog are drawn over it.
- The server holds every position, so all browsers in a room see the same thing. Telnet and SSH players are placed and moved by what they do and need no new commands. NPCs walk in from the door and out to it at the same pace as players.
- The scene can be hidden, and everything it does can also be done with text and buttons.

Every room of the world has a floor plan (a test requires it). New rooms made with `create` or `dig` get an empty one, and `dig`, `link` and `unlink` add and remove its doors.

#### Giving a room a floor plan

A room implements `IHasFloorPlan` ([Mud/IHasFloorPlan.cs](Mud/IHasFloorPlan.cs)): rows of characters, what each character means, which character is the door of which exit, and where NPCs, items and arriving players stand. [World/Rooms/tavern.cs](World/Rooms/tavern.cs) is an example. The tile names are listed in `World/data/tiles.json`. A plan is a rectangle of 3 to 32 cells a side; walls stand on the edges of the cells and take up none. Water cannot be walked on. Give each piece of furniture an entry of the same name in the room's `Details` (`torch` for a wall torch), which is what **Examine** shows; a test requires it.

Saving either file takes effect at once. A plan with a fault gives the room no scene, the room otherwise works as before, and wizards are told why. Every visible exit needs a door; a door to a hidden exit is sent as wall.

### Room editor

A program of its own for building rooms the way The Sims does: walls drawn corner to corner (as wall, door or window, of stone, wood, brick or plaster), floors and wall coverings from a material library (the four materials and four indoor patterns), furniture, exits and spawn spots. What you build is written into the room's `.cs` file.

```bash
dotnet run --project tools/RoomEditor -c Release    # then open http://127.0.0.1:8095
```

| Key | Tool |
|-----|------|
| `V` | Move things (`R` turns a quarter, `Delete` removes) |
| `W` / `M` | Wall / whole room (`Shift` rectangle, `Ctrl` removes). With `W`, pick type and material; a click on a wall changes it |
| `F` / `P` | Floor / wall covering (`Shift`+click does the whole room) |
| `O` / `T` / `S` | Furniture / exit / spot |
| `X` / `I` | Sledgehammer / eyedropper |
| `Q` `E`, wheel, `Home` | Turn the view, zoom, walls up, cutaway or down |
| `Ctrl S` `Z` `Y` | Save, undo, redo |

Furniture and rugs can face south, west, north or east (`R` or a right click, on the one being placed or on one already in the room). The way they face is saved with the room, in `Facings`; a torch or a banner turns its back to that edge of its cell, so turning it moves it round the four edges. It is placed against a wall of its cell until you turn it.

The **Sprite maps** tab collects many materials in one picture with a list of where each piece is (the PixiJS spritesheet format), in `web/static/assets/materials/`. Each material that comes with the game has a sprite map of its own, so that the game fetches only what a room uses. Furniture, rugs, doors and windows are painted pictures in `objects/` there, listed in `objects.json`; the editor and the game draw the same ones, in rooms built with the editor and in the others. Run `npm run build` in `web/` and restart the server for the game to get new pictures.

- A room saved by the editor implements `IHasRoomDesign`. A room with an older floor plan is converted when it is opened and saved: its wall tiles become walls on the cell edges.
- Only rooms whose plan is written out in the source can be edited. The previous file is copied to `save/roomeditor/` before each save.
- The editor writes code that the server compiles, so it listens on this machine only.

### Encrypted access over SSH

The server can also accept SSH logins (your player name with a password or a key). It is off by default; enable it in `appsettings.json`:

```json
"Ssh": { "Enabled": true, "Port": 2222, "BindAddress": "127.0.0.1" }
```

On start the server prints `SSH listening on ...` and the host key fingerprint (`SHA256:...`). The key is created on first start in `hostkeys/` (gitignored) and stays the same after that; keep the file safe and check the fingerprint the first time you connect.

- **OpenSSH:** `ssh -p 2222 -l you@example.com localhost` (the user name is your email address)
- **PuTTY:** Connection type *SSH*, host and port 2222, then *Open*. Compare the fingerprint in the host key dialog with the one the server printed. Only a shell is offered: commands, SFTP and port forwarding are refused.

Key exchange prefers the post-quantum hybrid `mlkem768x25519-sha256` when both sides support it (checked with OpenSSH 10.6 and PuTTY 0.85; Windows' bundled OpenSSH 9.5 is too old and falls back to a classical exchange).

**New players** create their account in the web client; `ssh new@host` answers with its address. At most three new accounts can be asked for per network address and hour. `"Player": { "AllowRegistration": false }` takes no new players at all.

**Public-key login.** Log in once with your password and run `sshkey add <the line from your .pub file>` (also `sshkey list` and `sshkey remove <number>`; at most 10 keys). After that `ssh -i <key> -p 2222 -l you@example.com host` logs in without a password. The server supports ECDSA (nistp256/384/521) and RSA keys, **not ed25519**, so create one with `ssh-keygen -t ecdsa`. Verified with OpenSSH 10.6; PuTTY needs the key converted to its own format, which is not tested here.

**Limits.** Connections (in total and per address), login time, typed lines per second, new accounts, password guesses and LLM calls are capped; the settings and what they do are in [SECURITY.md](SECURITY.md).

### Let a language model play

[tools/llmbot](tools/llmbot/README.md) is a small bot that connects as an ordinary player and plays with a model run by Ollama: `python tools/llmbot/bot.py`.

## Commands

### Navigation
- `look` / `l` — show current room
- `look at <target>` / `l <target>` — examine room details, items, NPCs, or players
- `go <exit>` — move via an exit (triggers IOnLeave/IOnEnter hooks)
- `n` / `s` / `e` / `w` / `u` / `d` — direction shortcuts (north/south/east/west/up/down)
- `quit` / `q` — disconnect and save player data

### Items & Inventory
- `get <item>` / `take <item>` — pick up an item from the room (items have aliases, e.g., "sword" or "blade")
- `drop <item>` — drop an item to the room
- `inventory` / `inv` / `i` — list carried items with weights
- `examine <item>` / `exam` / `x` — show item's detailed description
- `eat <item>` / `drink <item>` (`quaff`) — eat food, drink ale and potions
- `read <object>` — read signs, books, scrolls
- `score` — show player stats (HP, Level, XP, Wealth)

### Equipment
- `equip <item>` / `wield` / `wear` — equip an item from inventory
- `unequip <slot>` / `remove` — unequip item from a slot
- `equipment` / `eq` — show equipped items with stats

### Combat
- `kill <target>` / `attack` — start combat with a target
- `flee` / `retreat` — attempt to escape combat (50% chance)
- `consider <target>` / `con` — estimate target difficulty
- A player who dies wakes in the village square with half HP

### Adventure
- `quest` / `bounties` — list your bounties; `quest take <name>` at the notice board in the village square, `quest drop <name>` anywhere
- `spells` — your focus, and how strong each spell is right now
- `cast spark|moonfire <target>` / `cast mend` — spark likes rain and storms, moonfire likes the night, mend likes the sun; all are weaker indoors
- `gossip` / `rumours` — listen to what is said about people, in the tavern
- Three kills of one kind give your weapon a name ("a rusty sword called Wolfbane") and extra damage

### Social

Talking:
- `say <message>` — speak to the room
- `tell <person> <message>` / `ask <person> <question>` — speak to one living in the room; the others hear it
- `whisper <player> <message>` — private message to a player anywhere
- `shout <message>` — shout, heard in adjacent rooms too
- `chat <message>` / `ooc` — the open channel to all players; `chat on|off`
- `emote <action>` / `em` / `:` — custom emote (e.g., "emote looks around")
- `bow`, `wave`, `laugh`, `smile`, `nod`, `shake`, `shrug`, `sigh`, `cheer`, `think`, `cry`, `dance`, `yawn` — pre-defined emotes

Presence:
- `who` — list online players, where they are and who is away
- `sit [on <chair|bench|ground>]`, `sleep`, `stand` — postures
- `appearance [<part> [<choice> [<colour>]]]` — show or change what your figure looks like (in the web client: "Change appearance" in the Actions menu or the menu on yourself)
- `turn <left|right|around|north|...>`, `turn to <someone>` / `face` — turn your figure in the scene (Q and E in the web client, and ↺ ↻ in the menu on yourself)
- `afk [text]` — show that you are away (set by itself after 10 minutes without input)
- `pose [text|clear]` — a short line next to your name in the room
- `desc`, `title`, `bio`, `profile [player]` — how others see you

Together:
- `friends [add|remove <player>]`, `join <friend>` — keep a friend list and go to a friend
- `group` — form a group of up to 6 that shares kills; `gt <message>` talks to it
- `follow <player>` / `unfollow` / `lose [player]` — walk after someone, or shake off followers
- `praise <player>`, `warn <player>`, `reputation [player]` — how the village sees you
- `ignore [player]` / `unignore <player>` — stop hearing someone
- `report [player] <text>` — tell the wizards about a problem

In certain rooms:
- `mail` (post office) — `mail send <player> <text>`, `mail give [quantity] <item> to <player> [: text]`, `mail read|take|delete <n>`
- `fame` (tavern) — the village's hall of fame

### Utility
- `help` / `?` — show command help (wizard commands shown only for wizards); `help social` for the social commands
- `guide` — the welcome guide for new players
- `brief` / `verbose` — short or full room descriptions when you walk in
- `alias <name> <text>` / `unalias <name>` — your own short commands
- `yes` / `no` — answer a question a command has asked
- `password` — change your password (asks for it without echo)
- `sshkey list|add|remove` — manage the public keys that may log you in over SSH
- `score` / `sc` — show detailed player stats (HP bar, XP, level, wealth)
- `time` — show server time and playtime
- `colors on|off` — toggle ANSI color codes for terminal output
- `exchange <amount> <coin> to <coin>` — convert between coin types (e.g., `exchange 1 gold to silver`)

### Coins & Economy
- `get 50 gold` / `get all copper` — pick up specific coin amounts
- `drop 25 silver` — drop specific coin amounts
- Coins auto-merge when placed in same container
- Exchange rates: 1 GC = 100 SC = 10000 CC

### Wizard Commands
These commands are visible in `help` and executable only for wizard users:
- `blueprints` — list loaded blueprints
- `objects` — list loaded instances
- `clone <blueprintId>` — create a new instance in current room
- `destruct <objectId>` — remove an instance
- `stat <id>` — show blueprint or instance info
- `reset <objectId>` — trigger IResettable.Reset on an object
- `reload <blueprintId>` — recompile and update all instances (preserves state)
- `unload <blueprintId>` — unload blueprint and all its instances
- `patch <objectId> [key] [value]` — view or modify object state at runtime
- `goto <home|room-id>` — teleport to home room or any room by ID
- `pwd` — print current working directory (within World/)
- `ls [path]` — list directory contents
- `cd <path>` — change working directory
- `cat <file>` — display file with line numbers
- `more <file> [start] [lines]` — display file with paging
- `edit <file>` — nano-style in-game file editor (Ctrl+O save, Ctrl+X exit)
- `ledit <file> [line# [text]]` — line-based editor (no ANSI required, see below)
- `perf` — show driver loop timings and performance stats
- `where <id|name|alias>` — find where an object is located (aliases: locate, find)
- `trace <npc>` — watch NPC AI decisions live (off to stop)
- `create <type> <name> [variant]` — scaffold new world objects from templates
- `force <npc> <command>` — make an NPC execute a command
- `link <dir> <room> [--oneway] [--hidden]` — link current room to an existing room
- `unlink <dir> [--both]` — remove an exit from the current room
- `dig <dir> <room> [outdoor] [--oneway]` — create a new room and link it
- `save` — save world state to `save/world.json` in the directory you start the server from, next to `players/` (also auto-saves on shutdown, and the world and the players who are in are saved every 5 minutes while the game runs; see `GameLoop.AutoSaveIntervalMinutes`). A save file that cannot be loaded in full is first copied to `world.json.<time>.kept`; rename it back to `world.json` once the cause is fixed
- `load` — restore world state from save file (also auto-loads on startup)
- `goal <npc> [type [importance] [target]]` — view or set NPC goals
- `kb <get|set|search|delete> ...` — manage world knowledge base
- `story <prompt>` — generate lore/story text using LLM
- `heal <target> [amount|full]` — restore HP to a target
- `zap <target> [--force]` — instantly kill a target
- `echo [to <room>] <message>` — send message to room without attribution
- `move <object> to <dest>` — move object to another container
- `summon <target>` — bring player or NPC to your location
- `users` — list connected sessions
- `ban <player> [reason]` / `unban <player>` — manage player bans
- `shutdown [delay]` — initiate graceful server shutdown
- `reports [count]` — read the players' reports
- `forgetplayer <player>` — erase a player from the NPC histories and summaries
- `summary <npc> <player> [clear]` — show or clear what an NPC remembers of a player
- `usage` — show memory, disk and database use

### Wizard Filesystem
Wizards can navigate the `World/` directory using Unix-like commands:
- Root `/` = `World/`
- Paths support `.` (current) and `..` (parent)
- Wizards cannot navigate outside `World/`

### Line Editor (ledit)
The `ledit` command provides line-based file editing for terminals without full ANSI support:
- `ledit <file>` — display file with line numbers
- `ledit <file> <line#>` — show specific line
- `ledit <file> <line#> <text>` — replace line with text
- `ledit <file> +<line#> <text>` — insert text after line (use +0 for beginning)
- `ledit <file> -<line#>` — delete line
- `ledit <file> append <text>` — append line at end (creates file if needed)

**Examples:**
```
ledit start.cs              # Show start.cs with line numbers
ledit start.cs 5            # Show line 5
ledit start.cs 5 // comment # Replace line 5 with "// comment"
ledit start.cs +5 new line  # Insert "new line" after line 5
ledit start.cs -5           # Delete line 5
ledit start.cs append }     # Append "}" at end
```

### Create Command (Scaffolding)
The `create` command scaffolds new world objects from templates in `World/templates/`:
- `create room <name>` — create indoor room (Rooms/name.cs)
- `create room <name> outdoor` — create outdoor room (shows time/weather)
- `create npc <name>` — create simple NPC (no AI)
- `create npc <name> llm` — create LLM-powered NPC with AI behavior
- `create monster <name>` — create simple aggressive monster
- `create monster <name> llm` — create LLM-powered monster with AI
- `create item <name>` — create basic stackable item
- `create weapon <name>` — create equippable weapon
- `create armor <name>` — create equippable armor
- `create clothing <name>` — create clothes that are seen on the wearer

Templates use placeholders (`{{NAME}}`, `{{CLASS_NAME}}`, `{{DESCRIPTION}}`) that are replaced when creating the file.

### Room Building Commands (dig/link/unlink)
These commands manage room connections by editing source files:

**dig** — Create a new room and link it:
- `dig north tavern` — create Rooms/tavern.cs with bidirectional exits
- `dig east dungeon/cell1` — create in subdirectory
- `dig up tower outdoor` — create outdoor room (shows time/weather)
- `dig down basement --oneway` — one-way exit only

**link** — Add exits to existing rooms:
- `link north Rooms/tavern` — bidirectional link (creates exits in both directions)
- `link east Rooms/shop --oneway` — one-way exit only
- `link down Rooms/vault --hidden` — hide the exit from this room

**unlink** — Remove exits from rooms:
- `unlink north` — remove exit from current room only
- `unlink north --both` — remove both this exit and the reverse exit

All commands edit room source files directly and trigger hot-reload.

**Floor plans:** `create room` and `dig` give a new room a plan (15 by 15, walls or grass and a start place). `dig`, `link` and `unlink` put a door in the plan for each exit they add and take it away with the exit. Furniture is added by hand, and so are doors for exits written by hand (see "Giving a room a floor plan" above).

### Wizard Homes
Wizards can have personal home rooms at `World/Rooms/Homes/{letter}/{name}/home.cs`:
- `goto home` teleports the wizard to their home room
- Example: Wizard "Mats" has home at `World/Rooms/Homes/m/mats/home.cs`

### Terminal Line Editing
For ANSI-capable clients, the server provides readline-style line editing:
- **Up/Down arrows**: Navigate command history
- **Left/Right arrows**: Move cursor within line
- **Home/End** or **Ctrl+A/Ctrl+E**: Jump to start/end of line
- **Ctrl+K**: Delete from cursor to end of line
- **Ctrl+U**: Clear entire line
- **Backspace**: Delete character before cursor

## Configuration

Edit `appsettings.json` to customize driver settings:

```json
{
  "Server": {
    "Port": 4000,
    "TelnetEnabled": false,
    "BindAddress": "127.0.0.1",
    "MaxConnections": 100,
    "AllowPlaintextRemote": false,
    "LoginTimeoutSeconds": 120,
    "WelcomeMessage": "Welcome to JitRealm, {PlayerName}!",
    "MudName": "JitRealm",
    "Version": "0.29"
  },
  "Game": {
    "AdventureLayer": false
  },
  "Web": {
    "Enabled": false,
    "Port": 8080,
    "BindAddress": "127.0.0.1",
    "StaticPath": "web/build",
    "MaxConnections": 100,
    "LoginTimeoutSeconds": 30,
    "SessionHours": 12,
    "RememberMeDays": 30,
    "BehindProxy": false,
    "TrustedProxies": [],
    "AllowedOrigins": [],
    "CertificatePath": ""
  },
  "Email": {
    "Delivery": "file",
    "OutboxDirectory": "outbox",
    "Host": "",
    "Port": 2587,
    "UserName": "",
    "From": "jitrealm@gothiaai.se",
    "FromName": "JitRealm",
    "SiteUrl": "",
    "MaxPerAddressPerDay": 5,
    "MaxPerSourcePerDay": 20,
    "MaxPerDay": 200
  },
  "Ssh": {
    "Enabled": false,
    "Port": 2222,
    "BindAddress": "127.0.0.1",
    "HostKeyPath": "hostkeys/ssh_host_ecdsa_key.pem",
    "MaxConnections": 50,
    "MaxAuthAttempts": 3,
    "LoginTimeoutSeconds": 60
  },
  "Paths": {
    "WorldDirectory": "World",
    "SaveDirectory": "save",
    "SaveFileName": "world.json",
    "StartRoom": "Rooms/start.cs",
    "PlayerBlueprint": "std/player.cs",
    "PlayersDirectory": "players"
  },
  "GameLoop": {
    "LoopDelayMs": 50,
    "DefaultHeartbeatSeconds": 2,
    "AutoSaveEnabled": true,
    "AutoSaveIntervalMinutes": 5
  },
  "Combat": {
    "RoundIntervalSeconds": 3,
    "FleeChancePercent": 50,
    "UnarmedMinDamage": 1,
    "UnarmedMaxDamage": 3
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information"
    }
  },
  "Security": {
    "HookTimeoutMs": 5000,
    "CallOutTimeoutMs": 10000,
    "HeartbeatTimeoutMs": 5000,
    "VerboseLogging": false
  },
  "Player": {
    "StartingHP": 100,
    "CarryCapacity": 100,
    "RegenPerHeartbeat": 1,
    "XpMultiplier": 1.5,
    "BaseXpPerLevel": 100
  },
  "Performance": {
    "ForceGcOnUnload": false,
    "ForceGcEveryNUnloads": 25
  },
  "Llm": {
    "Enabled": true,
    "PauseWithoutPlayers": true,
    "Provider": "ollama",
    "OllamaUrl": "http://localhost:11434",
    "Model": "deepseek-v4.1-flash:1017-cloud",
    "Think": "false",
    "Temperature": 0.4,
    "MaxConcurrentRequests": 3,
    "MaxQueuedRequests": 8,
    "RepliesPerPlayerPerMinute": 12,
    "MaxTokens": 120,
    "TimeoutMs": 15000,
    "StoryModel": "deepseek-v4.1-flash:1017-cloud",
    "StoryThink": "false",
    "StoryTemperature": 0.9,
    "StoryMaxTokens": 900,
    "StoryTimeoutMs": 120000,
    "PromptsDirectory": "npcs",
    "EmbeddingModel": "mxbai-embed-large:latest",
    "DebugEnabled": false,
    "DebugLogPath": "llm_debug.log",
    "DebugVerbose": false
  },
  "Display": {
    "DefaultColorsEnabled": true
  },
  "Memory": {
    "Enabled": true,
    "ConnectionString": "",
    "UsePgvector": true,
    "EmbeddingDimensions": 1024,
    "MaxWriteQueue": 10000,
    "MaxWritesPerSecond": 200,
    "CandidateLimit": 500,
    "DefaultMemoryTopK": 10,
    "DefaultKbTopK": 5,
    "PurgeIntervalMinutes": 60,
    "MaxMemoriesPerNpc": 1000,
    "Retention": {
      "EventDays": 7,
      "ConversationDays": 7,
      "CombatDays": 90,
      "WitnessedDeathDays": 180,
      "GiftReceivedDays": 180
    }
  }
}
```

Among the settings not listed in the file: `Server.MaxConnectionsPerAddress` and `Ssh.MaxConnectionsPerAddress` (10, this machine not counted), `Player.AllowRegistration` (true), `Player.AutoAfkMinutes` (10), and in `Memory` `MaxEventsPerNpc` (2000), `PlayerSummaries` (true), `SummaryMinRows` (8) and `SummaryMinIntervalMinutes` (30). All settings are in [DriverSettings.cs](Mud/Configuration/DriverSettings.cs).

To use an OpenAI-compatible server for chat, set `Llm.Provider` to `openai` and `Llm.OpenAiUrl` to its address; embeddings still come from Ollama.

The server deletes expired NPC memories at start and then every `PurgeIntervalMinutes` (0 turns this off). Each NPC keeps at most `MaxMemoriesPerNpc` long-term memories; the least important and oldest go first. `Retention` sets how long each kind of memory lives (0 = forever). Deletion cannot be undone, so back up the database before lowering these values.

What an NPC remembers of a player for good is a short text of its own, which the model rewrites when there is enough new in the history (`SummaryMinRows` rows, or a shorter talk that is a day old) and at least `SummaryMinIntervalMinutes` have passed since the last time. It does not expire. Wizards read or clear it with `summary <npc> <player> [clear]`, and `forgetplayer` or `--forget-player` erases the player from both histories and summaries. `Memory.PlayerSummaries: false` turns it off.

Command-line arguments override config file settings (e.g., `--port 23`).

## Tests

```bash
dotnet test JitRealm.Tests -c Release
```

Name the project: `dotnet test` in the repository root runs no tests.

The database tests are skipped unless `JITREALM_TEST_PG` names a PostgreSQL server with pgvector and a user that may create databases, for example `Host=localhost;Port=5432;Username=postgres;Password=...`. They create a database of their own and drop it afterwards.

The web client has its own checks:

```bash
cd web
npm test              # unit tests
npm run check         # types
npm run design:lint   # design rules
npm run build
npm run e2e           # Playwright, against a server of its own on port 8180
```

The end-to-end tests start `bin/Debug/net11.0/JitRealm.dll`, so build the server (`dotnet build`) and the client first. They need Playwright's Chromium (`npx playwright install chromium`). After an intended change of how the scene looks, update the reference pictures with `npm run e2e -- visual.spec.ts --update-snapshots`.

The scripts that make the pictures have tests too: `python -I tools/art/test_check_assets.py`.

GitHub runs the .NET tests on Linux and Windows, and the web client's checks except the end-to-end tests. A push to `main` is put on the staging site when its checks are green ([deploy.yml](.github/workflows/deploy.yml)).

## Roadmap

Earlier milestones and what is not built yet: [docs/ROADMAP.md](docs/ROADMAP.md)

## License

MIT — see [LICENSE](LICENSE).
