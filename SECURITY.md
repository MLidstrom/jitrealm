# Security Policy

JitRealm compiles and executes C# source files at runtime.

If you expose this over the network, treat world code as **untrusted** and implement sandboxing
(e.g., separate process + restricted API surface).

What the driver does limit today: world code gets other objects' state only as a read-only view
(`ISandboxedWorldAccess.GetStateStore` returns `IReadOnlyStateStore`) and changes the world through
`IMudContext`. It does not stop world code from calling methods on live objects returned by
`GetObject<T>()`, so the sandbox is not a security boundary against hostile code.

## Remote players (TLS)

Telnet is not encrypted: passwords and everything else cross the network in clear text. The server
therefore listens on `127.0.0.1` by default, and prints a warning when `--bind` opens it to other
machines. Do not expose it directly to the internet.

For remote players, keep JitRealm on `127.0.0.1` and terminate TLS in a proxy that listens on the
public address. With stunnel (server mode):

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

## Secrets

Keep API keys and database passwords in `.env` (gitignored) or in environment variables.
Never put them in `appsettings.json`, source code or other tracked files.
If a key has been exposed, revoke it with the provider and issue a new one.
