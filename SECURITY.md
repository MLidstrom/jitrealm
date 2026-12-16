# Security Policy

JitRealm compiles and executes C# source files at runtime.

If you expose this over the network, treat world code as **untrusted** and implement sandboxing
(e.g., separate process + restricted API surface).

What the driver does limit today: world code gets other objects' state only as a read-only view
(`ISandboxedWorldAccess.GetStateStore` returns `IReadOnlyStateStore`) and changes the world through
`IMudContext`. It does not stop world code from calling methods on live objects returned by
`GetObject<T>()`, so the sandbox is not a security boundary against hostile code.

## Remote players

Telnet is not encrypted: passwords and everything else cross the network in clear text. The server
therefore listens on `127.0.0.1` by default, and prints a warning when `--bind` opens it to other
machines. Do not expose it directly to the internet.

For remote players use the built-in SSH server (`Ssh.Enabled`, see the README). Only a shell is served:
exec, SFTP and port forwarding are refused, one shell per connection. Logins share the telnet rules:
bans are enforced and repeated wrong passwords are throttled per address. The host key is stored in
`hostkeys/` (gitignored); players should verify its fingerprint on first connect, and anyone who gets
the key file can impersonate the server. Anyone can create an account over SSH by connecting as the reserved user `new` (any password), like on telnet; `Ssh.AllowRegistration=false` turns that off, and each address gets at most three new accounts per hour. Players can also authorize ECDSA or RSA public keys with the in-game `sshkey` command (stored in the account file, at most 10); the SSH library verifies the client's signature, and a test checks that offering someone else's public key without owning it is refused. Failed key offers are not counted towards the guessing limit, because public keys cannot be guessed, but each connection may offer at most 20.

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

## Limits on connections

- Telnet accepts at most `Server.MaxConnections` (100) connections at once; SSH has `Ssh.MaxConnections`.
- A connection that has not logged in within `Server.LoginTimeoutSeconds` (120) is closed.
- A typed line is cut at 4096 characters, and the server stops reading from a client while 100 of its lines wait.
- Each address gets at most three new accounts per hour, over telnet and SSH alike. The local console is not limited.
- Wrong passwords are throttled per address, and after ten in 15 minutes per account for five minutes. This means
  someone can keep a known account's password login locked; public key login is not affected.
- New players cannot take the villagers' names or words that sound like staff (`Server.ReservedNames`).

## Secrets

Keep API keys and database passwords in `.env` (gitignored) or in environment variables.
Never put them in `appsettings.json`, source code or other tracked files.
If a key has been exposed, revoke it with the provider and issue a new one.

If PostgreSQL runs on another machine, set `JITREALM_PG_SSLMODE=VerifyFull`. Npgsql's default (`Prefer`) falls back to an unencrypted connection and does not verify the server. The server warns at startup when this applies.

## LLM NPCs

What players say and do near an LLM NPC is part of the prompt, together with their names. With a
cloud model (a name ending in "cloud") it leaves the machine. Treat what the model answers as
untrusted:

- `cmd:`, `goal:`, `plan:` and `step:` are broken up in events, the room's recent events and
  recalled memories before the model sees them, so repeating a player's words gives no command.
  A player can still talk a model into writing a command of its own, so an NPC should have no
  capability you would not let a player use through it.
- One answer runs at most two commands besides speech and emotes.
- At most `Llm.MaxConcurrentRequests` NPC requests run at once, `Llm.MaxQueuedRequests` wait, and
  one player causes at most `Llm.RepliesPerPlayerPerMinute` replies.
