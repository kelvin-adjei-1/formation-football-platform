# Formation Football Platform

Local-first football data foundation based on [the software design plan](./FormationFootballPlatform_Software_Design_Plan.pdf).

## What is implemented

This is the first **vertical-slice MVP**, not all of Volume 1: synthetic competition, season, team, player, participation, source-identity and fixture records; a PostgreSQL schema and migrations; a repeatable demo-data loader; read-only ASP.NET Core endpoints; and an Angular fixture browser, competition catalog/detail pages, filtered team directory with team profiles, debounced player search with player profiles, and routed match details. Competition, season and player filters are persisted in the URL and retained when returning from match details; team-directory filters are also URL-backed. No external football data is included. Times are stored in UTC and shown in the browser's local time.

The loader only inserts fixed synthetic records if missing. It is not a general import pipeline, does not update existing records, and must not be used concurrently. `FootballDbContext` validates external identity targets and match/team-season participation when saving through the application; these polymorphic cross-row checks are not database constraints and do not protect writes that bypass the application. Competition, season, team and player read APIs, team/player detail reads, and competition, season and match cursor pagination are implemented; admin/import APIs, authentication, deployment hardening and the rest of the design are not yet implemented. Do not expose this prototype publicly or use it for production data.

See [architecture](./ARCHITECTURE.md) for the implemented system structure and [phase plans](./PHASES.md) for remaining work and release gates.

Synthetic-data scope and the explicitly blocked source/provider decisions are recorded in [PROJECT_DECISIONS.md](./PROJECT_DECISIONS.md). Do not connect or assume a live football provider until that provider and its rights have been selected and documented.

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

- `GET /api/v1/competitions?country=GB&type=league&active=true&pageSize=100&cursor=<cursor>`: competitions optionally filtered by exact country code, type and active flag, ordered by name and ID. Results include `type` and `isActive`.
- `GET /api/v1/competitions/<uuid>`: one competition with a `seasonsUrl` link; a missing competition returns HTTP 404 problem details.
- `GET /api/v1/seasons?competitionId=<uuid>&status=active&pageSize=100&cursor=<cursor>`: seasons optionally filtered by competition and status (`upcoming`, `active`, or `completed`), ordered by descending start date and ID. The response includes each season's status.
- `GET /api/v1/teams?seasonId=<uuid>&competitionId=<uuid>&country=GB&q=city&pageSize=20&cursor=<cursor>`: teams optionally filtered by season participation, competition participation, exact country code, and case-insensitive name substring; ordered by name and ID. Search text is trimmed. Results include name, short name and country code.
- `GET /api/v1/teams/<uuid>`: one team's canonical profile fields; a missing team returns HTTP 404 problem details.
- `GET /api/v1/players?q=alex&pageSize=20&cursor=<cursor>`: players optionally filtered by a trimmed, case-insensitive display-name substring; ordered by display name and ID. Results include display name, first/last name, birth date and nationality code. Roster-based filters are not available until that relationship is implemented.
- `GET /api/v1/players/<uuid>`: one player's canonical profile fields; a missing player returns HTTP 404 problem details.
- `GET /api/v1/matches?seasonId=<uuid>&teamId=<uuid>&status=finished&from=<timestamp>&to=<timestamp>&pageSize=20&cursor=<cursor>`: fixtures optionally filtered by season, either participating team, status (`scheduled`, `postponed`, `cancelled`, or `finished`), and kickoff time. `from` is inclusive and `to` is exclusive; timestamps must be ISO 8601 with an explicit UTC offset and are normalized to UTC. Ordered by UTC kickoff then ID. Page size is 1–100; repeat filters when using `nextCursor`. A null cursor means the last page.
- `GET /api/v1/matches/<uuid>`: one match with canonical home/away teams and optional score; a missing match returns HTTP 404 problem details.

All list endpoints return `{ "items": [...], "nextCursor": "..." }`; `pageSize` defaults to 20 and must be 1–100. Pass `nextCursor` to retrieve the following page; a null cursor means the last page. Invalid season or match statuses, team IDs, date ranges, active values, page sizes, and malformed or wrong-endpoint cursors return HTTP 400 problem details. Competition country and type filters and team country filters use exact matches. Team and player search filters use trimmed, case-insensitive name substrings. Data is read-only; there are no admin endpoints. These preliminary contracts are not yet the full design-plan API.

Every API response includes `X-Correlation-ID`. Clients may provide a non-empty, control-character-free ID up to 64 characters; otherwise the API generates a UUID. Use the response header to correlate logs and support requests.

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
