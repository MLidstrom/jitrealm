# Security Policy

JitRealm compiles and executes C# source files at runtime.

If you expose this over the network, treat world code as **untrusted** and implement sandboxing
(e.g., separate process + restricted API surface).

## Secrets

Keep API keys and database passwords in `.env` (gitignored) or in environment variables.
Never put them in `appsettings.json`, source code or other tracked files.
If a key has been exposed, revoke it with the provider and issue a new one.
