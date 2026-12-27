# Contributing

PRs are welcome.

## Dev setup

- .NET 11 SDK
- `dotnet restore`
- `dotnet run`
- `dotnet test JitRealm.Tests` (run before opening a PR; `dotnet test` in the root runs no tests)
- For changes in `web/` (Node.js 22): `npm ci`, then `npm test`, `npm run check`,
  `npm run design:lint`, `npm run build` and `npm run e2e` (see the README)

## World objects

World objects live under `World/` and are compiled at runtime.
They should implement `IMudObject` (or `IRoom` for rooms).
A room that should be drawn in the graphical client also implements `IHasFloorPlan`.
