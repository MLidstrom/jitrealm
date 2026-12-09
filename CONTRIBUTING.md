# Contributing

PRs are welcome.

## Dev setup

- .NET 10 SDK
- `dotnet restore`
- `dotnet run`
- `dotnet test JitRealm.Tests` (run before opening a PR)

## World objects

World objects live under `World/` and are compiled at runtime.
They should implement `IMudObject` (or `IRoom` for rooms).
