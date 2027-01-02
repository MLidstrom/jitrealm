# Security Policy

JitRealm compiles and executes C# source files at runtime.

## World code

**Whoever can write in `World/` has the same rights as the server process.** That includes every
wizard, through `edit`, `ledit`, `patch` and the building commands. Give wizard rights only to people
you would give the server's account on the machine.

The sandbox stops mistakes and casual misuse, not a hostile author. World code is refused:

- the namespaces for files, network, processes, reflection, interop and code generation
- `Console`, `Environment`, `Type`, `Activator`, threads and a few more types
- the driver's classes and structs, except those in `SecurityPolicy.AllowedDriverTypes`
  (interfaces, enums, delegates and attributes are allowed)

It can still call methods on the live objects and daemons `GetObject<T>()` returns, start background
tasks that never end, and use up memory or CPU. Running code you do not trust would need a separate
process with limited rights, which JitRealm does not have.

Hooks, heartbeats and callouts have a time limit. After three timeouts the hook is left alone until
world code is reloaded, and `perf` lists it. Other calls into world code have no limit: `OnLoad`,
room events, commands and local commands. A loop that never ends in one of them stops the server.

## Remote players

Telnet is off by default (`Server.TelnetEnabled=false`), because it is not encrypted: passwords and
everything else cross the network in clear text. When it is turned on it listens on `127.0.0.1`, for
tools on the same machine. The server does not start with telnet open to other machines
unless `Server.AllowPlaintextRemote=true`, and then it prints a warning. Do not expose it directly to the internet.

For remote players use the built-in SSH server (`Ssh.Enabled`, see the README). Only a shell is served:
exec, SFTP and port forwarding are refused, one shell per connection. Logins share the telnet rules:
bans are enforced and repeated wrong passwords are throttled per address. The host key is stored in
`hostkeys/` (gitignored); players should verify its fingerprint on first connect, and anyone who gets
the key file can impersonate the server. The user name is the player's email address. No account can be created over SSH or telnet. Players can also authorize ECDSA or RSA public keys with the in-game `sshkey` command (stored in the account file, at most 10); the SSH library verifies the client's signature, and a test checks that offering someone else's public key without owning it is refused. Failed key offers are not counted towards the guessing limit, because public keys cannot be guessed, but each connection may offer at most 20.

Telnet-only alternative: keep JitRealm on `127.0.0.1` and terminate TLS in a proxy that listens on
the public address. With stunnel (server mode):

```ini
[jitrealm]
accept = 0.0.0.0:4443
connect = 127.0.0.1:4000
cert = /etc/stunnel/jitrealm.pem
sslVersionMin = TLSv1.2
```

Players connect with a TLS-capable client, for example `openssl s_client -connect host:4443` or
`ncat --ssl host 4443`. JitRealm sees every connection as coming from `127.0.0.1`. An HAProxy
frontend in `mode tcp` with `bind :4443 ssl crt ...` works the same way.

The stunnel settings above follow its documentation but have not been run against this server.

## Web client

The web server is off unless `Web.Enabled=true` or `--web` is given, and listens on `127.0.0.1`. For
players elsewhere put it behind a reverse proxy with TLS, or give it a certificate
(`Web.CertificatePath`, password in `JITREALM_Web__CertificatePassword`). Behind a proxy set
`Web.BehindProxy=true` and list the proxy's address in `Web.TrustedProxies`; without that every player
appears to come from the proxy, and they share the limits per address. A plain server that other
machines can reach sets `Secure` cookies, which browsers do not send back over HTTP, so logging in
does not work there by design.

- Who may log in and who may be created is decided by the same code as for telnet and SSH: bans,
  throttling, three new accounts per network address and hour, the name and password rules.
- A login is a random 256-bit token in an `HttpOnly`, `SameSite=Lax` cookie; the server keeps only
  its hash, in memory. It lasts `Web.SessionHours` (12), or `Web.RememberMeDays` (30), at most five per
  account. Logging out, a restart, a changed password or a ban ends it. A player is in once: the
  newest browser takes over from an older one.
- Logging in and opening `/ws` require the `Origin` of the server itself (or of `Web.AllowedOrigins`).
- Game text is sent as data, never as HTML. The pages have a Content-Security-Policy that allows only
  files from the server and the client's own start script.
- At most `Web.MaxConnections` (100) connections; a message is at most 8 KB and a command 1,024
  characters; 5 commands a second with a burst of 10; a client that stops reading is dropped (at
  most 512 messages or 1 MB wait for it).
- The graphical scene: the server holds every position and checks every step. Walking has a limit
  of its own, 10 a second with at most 10 waiting; a target outside the floor plan or on a blocked
  cell is refused. A browser is sent only the room its player is in. A hidden exit is not named in
  the scene (its door is sent as wall), speech bubbles follow `ignore`, `whisper` and `chat` make
  none, and a quiet room has no scene. Positions have no effect on the game's rules.

## Email addresses and the links in the mail

- Players log in with their email address. It is unique, kept in the account file, and shown only to
  its owner. It is not given to other players, NPCs or the language model, and not written to the log;
  a failed mail is logged by its kind and the type of the error.
- An account is created when the link in the mail is used, not before. The link opens a page with a
  button, since some mail programs open links by themselves.
- Registration and "forgot password" answer the same whether or not the address has an account; its
  owner gets a mail that says so. The time the answer takes is not meant to tell either.
- A link holds a random 256-bit secret after the `#`, which browsers do not send to servers. Only its
  hash is stored (`players/emails/tickets.dat`). It works once: for 24 hours, or one hour for a
  password. Changing the password makes the links mailed before it worthless.
- A new address for an existing player is confirmed with the link and the password, so a mistyped
  address does not give a stranger the player. The old address is told.
- A new password from a link ends every login of the player, also one that is in the game.
  SSH keys stay: check them with `sshkey list` if someone else has been in.
- Mail is limited to 5 to an address, 20 asked for from a network address and 200 in all per 24 hours
  (`Email.MaxPer...`), counted in memory, so a restart starts over.
- The links start with `Email.SiteUrl` and never with the host name of a request, which anyone can choose.
- The mail service's password belongs in `JITREALM_Email__Password`. Nothing is sent without TLS.
- With `Email.Delivery=file` the mail is written to `outbox/` (gitignored): links in it log in, so treat it
  like `players/`. A server open to others does not use it, and takes no new players until it can send.
- Deleting an account removes its folder, what the NPCs remember of the player, and the address. Letters to
  other players stay with them. Wizards' accounts are deleted by hand.

## Limits on connections

- Telnet accepts at most `Server.MaxConnections` (100) connections at once; SSH has `Ssh.MaxConnections`.
  One address gets at most `Server.MaxConnectionsPerAddress` and `Ssh.MaxConnectionsPerAddress` (10) of
  them; this machine itself is not counted.
- An SSH connection stays only with an open shell, and ends with it.
- Telnet and SSH run five typed lines a second after a burst of twenty; the rest wait.
- A connection that has not logged in within `Server.LoginTimeoutSeconds` (120) is closed.
- A typed line is cut at 4096 characters, and the server stops reading from a client while 100 of its lines wait.
- Each network address can ask for at most three new accounts per hour. The local console is not limited.
  Ten tries at a taken name within an hour stop registration from the address as well.
  `Player.AllowRegistration=false` takes no new players at all.
- IPv6 addresses are counted by their /64 network in the login and registration limits.
- Wrong passwords are throttled per address (a successful login does not clear the count), and after ten in 15 minutes per account for five minutes. This means
  someone can keep a known account's password login locked; public key login is not affected.
- A port out of range or a negative limit in the configuration stops the server at start.
- New players cannot take the villagers' names or words that sound like staff (`Server.ReservedNames`).

## Player names and files

Player names become file names. `PlayerAccountService` builds no path from anything but 3-20 letters
and digits, and does not use an account file that names another account.

## Secrets

Keep API keys and database passwords in `.env` (gitignored) or in environment variables.
Never put them in `appsettings.json`, source code or other tracked files.
If a key has been exposed, revoke it with the provider and issue a new one.

If PostgreSQL runs on another machine, set `JITREALM_PG_SSLMODE=VerifyFull`. Npgsql's default (`Prefer`) falls back to an unencrypted connection and does not verify the server. Without it the server starts without NPC memory and says why; `Memory.AllowUnverifiedRemote=true` connects anyway.

## Wizard rights

A player is a wizard when `IsWizard` is true in their account file under `players/`. No command in
the game sets it, and new accounts never have it; the local console plays as the account says. So
whoever can write those files can make a wizard: keep `players/`, `save/`, `hostkeys/` and `.env`
readable and writable by the server's user only.

## Logs

`save/server.log` is a copy of what the server writes to the console: start-up, warnings, errors, and logins
with player names and network addresses (never email addresses). It never holds passwords (the database password is masked). It is
kept to `ServerLog.MaxMegabytes` (20) plus one older file; treat it as private like `players/`.

`Llm.DebugEnabled` is off by default. When on, `llm_debug.log` holds NPC prompts and answers,
including player names and what players said (`DebugVerbose` writes them in full). Treat the file as
private and delete it when you are done. API keys are sent as a header and are not written to it.

## LLM NPCs

What players say and do near an LLM NPC is part of the prompt, together with their names. With a
cloud model (a name ending in "cloud") it leaves the machine. Treat what the model answers as
untrusted:

- With a memory database, everything an LLM NPC sees and hears is stored for 7 days
  (`Memory.Retention.EventDays`), at most 2,000 rows per NPC: what players say, tell each other
  in the room and do, not whispers or the chat channel. A wizard erases a player from these
  histories with `forgetplayer <player>` (or `--forget-player <player>` with the server stopped).
  Long-term memories are separate and keep their own times.
- Each NPC also keeps a short text about each player it has talked with (`npc_player_summaries`),
  written by the model and never purged. The model is told to leave out passwords, addresses and the
  like, but that is no guarantee. `forgetplayer` erases these too, and `summary <npc> <player>` shows
  one. `Memory.PlayerSummaries=false` stops new ones from being written.
- `cmd:`, `goal:`, `plan:` and `step:` are broken up in events, the NPC's history and
  recalled memories before the model sees them, so repeating a player's words gives no command.
  A player can still talk a model into writing a command of its own, so an NPC should have no
  capability you would not let a player use through it.
- One answer runs at most two commands besides speech and emotes.
- At most `Llm.MaxConcurrentRequests` NPC requests run at once, `Llm.MaxQueuedRequests` wait, and
  one player causes at most `Llm.RepliesPerPlayerPerMinute` replies.
