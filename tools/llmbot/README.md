# llmbot

A language model plays JitRealm as an ordinary player, over telnet. Python 3.9 or later, standard library only. The model is reached through [Ollama](https://ollama.com).

## Make a character

Accounts are created in the web client, with an email address that is confirmed by mail. A bot reads no mail, so give its character an address by hand, with the server stopped:

1. `dotnet run`, choose 2 (Create new player), pick the name `Botolf` and a password, and `quit`.
2. `dotnet run -- --set-email Botolf botolf@bot.invalid`
3. Put the password in `tools/llmbot/data/botolf.password`, or in `JITREALM_BOT_PASSWORD`.

## Run

Telnet is off by default. Start the server with `Server.TelnetEnabled=true` (environment variable `JITREALM_Server__TelnetEnabled=true`), then from the repository root:

```bash
python tools/llmbot/bot.py --email botolf@bot.invalid
```

It plays until you stop it with `Ctrl+C`; it then logs out properly, so the character is saved. A builder (`--wizard`) also stops by itself when it says it is done. With a cloud model every turn costs money, so do not leave it running by accident.

| Option | Default | Meaning |
|--------|---------|---------|
| `--name` | `Botolf` | Character to play |
| `--email` | none | The address it logs in with. Without it the bot logs in with the name, which only works for a character that has no address on a server that asks for none |
| `--password` | `JITREALM_BOT_PASSWORD`, else `data/<name>.password` | Its password |
| `--host`, `--port` | `127.0.0.1`, `4000` | The server (telnet) |
| `--model` | `Llm.Model` in `appsettings.json` | Any chat model Ollama can run |
| `--think` | `high` with `--wizard`, else `medium` | How hard the model thinks: `off`, `low`, `medium`, `high`, `max`. DeepSeek V4.1 knows all but `off` as levels; the thinking is written to the prompts log |
| `--ollama` | `http://localhost:11434` | Ollama address |
| `--goal` | explore, arm yourself, do bounties | What the bot is trying to do, in your own words |
| `--turns` | no limit | Stop after this many decisions |
| `--delay` | `2` | Seconds between turns |
| `--flee-below` | `30` | Flees a fight below this HP percentage, without asking the model |
| `--plan` | `on` | `on`: the model makes a plan (steps toward the goal) thinking hard (`high`) and follows it, one step at a time; `off`: no plan |
| `--step` | off | Asks before each command (see below) |
| `--show-prompt` | off | Also print exactly what the model is given and answers |

## The plan

With `--plan on` the bot first asks the model for 3 to 7 steps toward the goal, thinking hard (`high`, or the level of `--think`). The plan is shown, saved in `data/<name>.memory.json` (it survives a restart; a new `--goal` throws it away) and given to the model every turn with the step it is on. The model says in its answer when a step is done or must be skipped.

It plans again when the plan is finished, when three commands in a row were refused by the game, after a flee from low HP, after 30 turns, and when you give advice with `--step`. With `--step` you see each new plan before the bot follows it: Enter accepts it, `q` stops, and anything else is advice that makes it plan again. The plan and the thinking behind it are in `data/<name>.prompts.log`.

## Steer it

With `--step` the bot shows what it wants to do and waits for you:

| You type | What happens |
|----------|--------------|
| Enter | The command is sent |
| `s` | It is skipped |
| `a` | The bot runs on without asking |
| `q` | The bot logs out |
| anything else | Advice to the bot; the command is not sent, and it decides again |

## See what the bot sees

The console shows everything the server sends the bot, a status line per turn, the model's reason and the command it chose.

The model gets more than the latest text: the map the bot has walked, its notes, its recent commands and its status. See that with `--show-prompt`, or follow the file from another terminal while the bot plays:

```powershell
Get-Content tools/llmbot/data/botolf.prompts.log -Wait -Tail 60
```

Files in `tools/llmbot/data/` (not in git):

| File | Content |
|------|---------|
| `<name>.log` | What the console showed, all runs |
| `<name>.prompts.log` | Instructions, prompts and raw answers, latest run |
| `<name>.memory.json` | Map and notes, kept between runs. Delete it to start over |
| `<name>.password` | Its password, if you put it there |

## Let the bot build

With `--wizard` the bot can create rooms and objects from inside the game, on its own:

```bash
python tools/llmbot/bot.py --name Mason --wizard --goal "Build a path from a suitable place down to a beach, check it, and say done."
```

The character must be a wizard. Make it as above, then set `"isWizard": true` in `players/m/mason/mason.json` while it is logged out.

It digs and links rooms with `dig`, `create`, `link` and `unlink`, and types its own C# in with `ledit`. It may only write files in `Rooms/`, `Items/` and `npcs/` that did not exist before it made them. Admin commands (`patch`, `zap`, `ban`, `shutdown` and the rest) are refused.

It writes real world code, which the server compiles in its sandbox. What others say in the game reaches the model, and could steer what it writes. Read the result (`git status`, `git diff World`) before you keep it.

## Limits

- Without `--wizard` the bot refuses to play a wizard character.
- Only listed commands are sent. `password`, `sshkey`, `quit` and (without `--wizard`) wizard commands are refused, whatever the model answers. Others in the game can still talk the model into things a player can do, such as giving away items.
- The bot counts as a logged-in player, so LLM-driven NPCs are active while it plays (`Llm.PauseWithoutPlayers`). With a cloud model both cost money.
- Telnet is off in the server, because it is unencrypted. Start the server with `JITREALM_Server__TelnetEnabled=true` to let the bot in, and keep the bot on the same machine as the server.
