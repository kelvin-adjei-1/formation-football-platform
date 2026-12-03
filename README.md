# Formation Football Platform

Local-first football data foundation based on [the software design plan](./FormationFootballPlatform_Software_Design_Plan.pdf).

## What is implemented

This is the first **vertical-slice MVP**, not all of Volume 1: synthetic competition, season, team, player, participation, source-identity and fixture records; a PostgreSQL schema and migrations; a repeatable demo-data loader; read-only ASP.NET Core endpoints; and an Angular fixture browser with season filtering and match pagination. No external football data is included. Times are stored in UTC and shown in the browser's local time.

The loader only inserts fixed synthetic records if missing. It is not a general import pipeline, does not update existing records, and must not be used concurrently. `FootballDbContext` validates external identity targets and match/team-season participation when saving through the application; these polymorphic cross-row checks are not database constraints and do not protect writes that bypass the application. The catalog endpoints currently return at most 100 records; only matches support cursor pagination. Player and team-season read APIs, admin/import APIs, authentication, deployment hardening and the rest of the design are not yet implemented. Do not expose this prototype publicly or use it for production data.

See [architecture](./ARCHITECTURE.md) for the implemented system structure and [phase plans](./PHASES.md) for remaining work and release gates.

## Prerequisites

- .NET 10 SDK and the EF Core CLI (`dotnet tool install --global dotnet-ef --version 10.0.10`, if not already installed).
- Node.js 22.12 or later compatible with Angular 21 and npm.
- PostgreSQL with an empty database and credentials with permission to apply migrations. Use a disposable local database for the demo.

## Run locally (PowerShell)

1. Create a local PostgreSQL database using your normal PostgreSQL administration tools. Set a connection string for that database in **each** terminal that runs a .NET command:

   ```powershell
   $env:ConnectionStrings__Football = Read-Host "Local PostgreSQL connection string"
   ```

   Its format is `Host=localhost;Port=5432;Database=<database>;Username=<user>;Password=<password>`. Do not commit credentials. Use separate least-privilege runtime and migration roles outside a disposable local environment.

2. From this directory, apply the migration explicitly, then load the synthetic data:

   ```powershell
   dotnet restore FormationFootballPlatform.sln
   dotnet ef database update --project src\FormationFootball.Infrastructure --startup-project src\FormationFootball.Infrastructure
   dotnet run --project src\FormationFootball.Ingestion.Worker
   ```

   Repeat the loader to verify the demo records are not duplicated. It is intended for local demos only. Review migration SQL with `dotnet ef migrations script --project src\FormationFootball.Infrastructure --startup-project src\FormationFootball.Infrastructure` before deploying it.

3. Start the API in that terminal:

   ```powershell
   dotnet run --project src\FormationFootball.Api --launch-profile http
   ```

   It listens at `http://localhost:5186`; development OpenAPI is available at `http://localhost:5186/openapi/v1.json`.

4. In a second terminal:

   ```powershell
   cd web\formation-football-web
   npm ci --legacy-peer-deps
   npm start
   ```

   Open `http://localhost:4200`. The development proxy forwards `/api` to the API. `--legacy-peer-deps` works around the installed npm peer-resolution failure; revisit it when updating the scaffold's tooling.

## API

- `GET /api/v1/competitions`: first 100 competitions, ordered by name and ID.
- `GET /api/v1/seasons?competitionId=<uuid>&status=active`: first 100 seasons, optionally filtered by competition and status (`upcoming`, `active`, or `completed`). The response includes each season's status.
- `GET /api/v1/matches?seasonId=<uuid>&pageSize=20&cursor=<cursor>`: fixtures ordered by UTC kickoff then ID. Page size is 1–100; use `nextCursor` from the preceding response, URL-encoded. A null cursor means the last page.

Invalid season statuses, match page sizes, and malformed cursors return HTTP 400 problem details. Data is read-only; there are no admin endpoints. These preliminary contracts are not yet the full design-plan API.

The current match statuses are `scheduled`, `postponed`, `cancelled`, and `finished`; only finished matches carry nonnegative scores. Season statuses are `upcoming`, `active`, and `completed`, with `active` as the default.

## Checks

```powershell
dotnet test FormationFootballPlatform.sln --filter "Category!=Integration"
cd web\formation-football-web
npm run build
npm test -- --watch=false
```

For PostgreSQL integration tests, use a disposable database named `formationfootball_test`. Its role must be allowed to create schemas. In the same PowerShell terminal that has `ConnectionStrings__Football` set to that database, run from the project directory:

```powershell
dotnet test tests\FormationFootball.Tests\FormationFootball.Tests.csproj --filter "Category=Integration"
```

Each test creates and removes its own uniquely named schema. The tests exercise migrations, database constraints, application-boundary referential validation, and demo-loader replay; they fail if the connection string is missing or names a different database. Contract tests, accessible browser flows, CI and operational validation are still required before release; see the phase plans.
