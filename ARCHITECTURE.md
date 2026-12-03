# Formation Football Platform Architecture

This document describes the implemented vertical slice, not the complete design-plan target. The current application is a local-first, read-only fixture browser backed by PostgreSQL and populated with synthetic demo data. For planned work and release gates, see [PHASES.md](./PHASES.md).

## System context

```mermaid
flowchart LR
    Browser["Angular web app<br/>localhost:4200"] -->|"GET /api/v1/*"| Api["ASP.NET Core API<br/>localhost:5186"]
    Api --> App["Application query contract"]
    App --> Infra["Infrastructure queries / EF Core"]
    Infra --> Db[("PostgreSQL")]
    Worker["Demo-data worker<br/>(one-shot process)"] --> Infra
    Infra --> Db
    Migrations["EF Core migrations"] -. "explicit schema updates" .-> Db
```

The browser uses the Angular development proxy to forward `/api` requests to the API. The worker is not a continuously running service: it inserts a fixed synthetic dataset and exits. There is no external data-source integration, queue, scheduler, authentication service, or production hosting topology in the implemented slice.

## Code organization

| Area | Responsibility | Main boundary |
|---|---|---|
| `web/formation-football-web` | Single-page Angular fixture browser; fetches catalog and match data and renders loading, empty, and error states. | `src/main.ts` bootstraps the root `App` component. `app.routes.ts` currently has no routes. |
| `src/FormationFootball.Api` | ASP.NET Core minimal API, dependency injection, HTTP error handling, development OpenAPI, and local CORS. | `Program.cs` maps the three `/api/v1` GET endpoints. |
| `src/FormationFootball.Application` | Read DTOs, generic page result, and `IFootballQueries` interface. | API depends on the query interface; infrastructure implements it. |
| `src/FormationFootball.Domain` | Canonical football records, audit contract, and match validity rule. | Referenced by infrastructure and the ingestion worker. |
| `src/FormationFootball.Infrastructure` | EF Core model, PostgreSQL provider, query implementation, match cursor codec, and schema migrations. | Implements `IFootballQueries`; referenced by API, worker, and tests. |
| `src/FormationFootball.Ingestion.Worker` | One-shot synthetic demo-data loader. | Executable entry point in `Program.cs`; writes through `FootballDbContext`. |
| `tests/FormationFootball.Tests` | Domain/cursor/model tests and PostgreSQL migration, constraint, and seed-replay integration tests. | Integration tests require the explicitly named disposable database described in [README.md](./README.md). |

### Dependency direction

```mermaid
graph TD
    Api --> Application
    Api --> Infrastructure
    Application --> Domain
    Infrastructure --> Application
    Infrastructure --> Domain
    Worker --> Infrastructure
    Tests --> Infrastructure
    Tests --> Domain
```

The domain project has no project references. The application project references the domain, although its current query DTOs are declared independently and do not expose domain entities. Infrastructure references both domain and application. The Angular app is a separate client and communicates with the API over HTTP/JSON.

## Request and data flow

1. The root Angular component requests competitions, seasons, and the first match page when initialized. Changing filters reloads seasons or matches; choosing a competition without a season suppresses the unfiltered match list.
2. The API resolves `IFootballQueries` to `FootballQueries` and uses a scoped `FootballDbContext` configured with Npgsql.
3. Query methods use no-tracking EF Core reads and project entities to application DTOs. Match results include home/away team names and an optional score.
4. Match pages use a URL-safe-by-client Base64 cursor containing UTC kickoff and match ID. Results are ordered by `(KickoffUtc, Id)`; fetching one extra row determines whether to return a next cursor.
5. The worker opens a database transaction, inserts deterministic demo records only when their IDs/source identities are absent, saves, commits, then exits. It is not a general importer and is not safe for concurrent execution.

## HTTP surface

All implemented endpoints are read-only and use the `/api/v1` prefix.

| Endpoint | Behavior |
|---|---|
| `GET /api/v1/competitions` | Returns up to 100 competitions ordered by name, then ID. No cursor or offset pagination. |
| `GET /api/v1/seasons?competitionId={uuid}&status={status}` | Returns up to 100 seasons, optionally filtered by competition and status (`upcoming`, `active`, or `completed`); response includes status, ordered by descending start date, then ID. |
| `GET /api/v1/matches?seasonId={uuid}&pageSize={n}&cursor={token}` | Returns a page of matches ordered by UTC kickoff, then ID. `seasonId` is optional, `pageSize` defaults to 20 and must be 1–100, and `nextCursor` is null on the last page. |

Invalid match page sizes and malformed cursors return HTTP 400 problem details. Exception handling and status-code pages are enabled. OpenAPI and permissive-origin CORS for `http://localhost:4200` are enabled only in Development. No authentication or authorization is configured; do not expose this prototype publicly.

## Persisted model

EF Core migrations in `src/FormationFootball.Infrastructure/Migrations` define the current PostgreSQL schema.

| Entity | Current role and relationships |
|---|---|
| `Competition` | Competition catalog record. A competition has seasons through `Season.CompetitionId`. |
| `Season` | Belongs to a competition; has start/end dates and a status of `upcoming`, `active`, or `completed` (`active` is the default). The database checks the status and date range and uniquely indexes `(CompetitionId, Name)`. |
| `Team` | Canonical team record with a stored normalized-name computed column and index. |
| `Player` | Canonical player record with a stored normalized-display-name computed column and index. Player participation/roster relationships are not implemented. |
| `TeamSeason` | Team participation in a season, represented by the composite primary key `(TeamId, SeasonId)` and a `ParticipationState`. |
| `ExternalIdentity` | Source/entity-type/external-ID crosswalk to a canonical ID. `(Source, EntityType, ExternalId)` is unique; `CanonicalId` is generic and is not a foreign key to a specific entity table. |
| `Match` | Belongs to a season and references home and away teams. Status is `scheduled`, `postponed`, `cancelled`, or `finished`; only finished matches have nonnegative scores. The database rejects identical teams and invalid status/score combinations. |

Foreign-key deletes from seasons, team-season participation, and matches are restricted. `FootballDbContext` validates season and match status rules, validates changed external identities against their declared canonical entity type, prevents deleting a canonical record while an external identity still references it, requires both match teams to have a `TeamSeason` row for the match's season, and prevents deleting a participation row still referenced by matches. Polymorphic and cross-row checks run at the application boundary rather than as database constraints; status rules are also enforced by database check constraints. Entity audit timestamps default to the database current timestamp and are set by `FootballDbContext` during `SaveChanges`/`SaveChangesAsync`.

## Configuration and local runtime

- The API and worker require `ConnectionStrings__Football` (or the matching .NET connection-string configuration key) to reach PostgreSQL. The API fails during startup if it is absent.
- `appsettings.json` contains logging levels and `AllowedHosts`; it does not contain a database connection string.
- `DesignTimeDbContextFactory` supports EF tooling and uses the environment variable when provided, otherwise a local development fallback.
- The Angular proxy at `web/formation-football-web/proxy.conf.json` forwards `/api` to `http://localhost:5186`.
- Apply migrations explicitly before running the demo worker. See [README.md](./README.md) for local prerequisites, commands, and disposable integration-test setup.

## Current limitations and boundaries

- The UI is one root-page fixture browser; router paths are not defined.
- Catalog endpoints stop at 100 records; only matches support cursor pagination.
- There are no player/team detail or search endpoints, write/admin APIs, or import-monitor UI.
- Synthetic data is the only supported loader input. Source licensing, identity resolution across real providers, and production ingestion operations remain future work.
- Authentication, production CORS policy, deployment, observability, backup/restore, and release automation are not implemented.
- This document records current behavior; the [phase roadmap](./PHASES.md) tracks the work required to extend and harden it.
