# Formation Football Platform Architecture

This document describes the implemented vertical slice, not the complete design-plan target. The current application is a local-first, read-only fixture browser backed by PostgreSQL and populated with StatsBomb Open Data. For planned work and release gates, see [PHASES.md](./PHASES.md).

## System context

```mermaid
flowchart LR
    Browser["Angular web app<br/>localhost:4200"] -->|"GET /api/v1/*"| Api["ASP.NET Core API<br/>localhost:5186"]
    Api --> App["Application query contract"]
    App --> Infra["Infrastructure queries / EF Core"]
    Infra --> Db[("PostgreSQL")]
    Worker["StatsBomb worker<br/>(resumable process)"] --> Infra
    Infra --> Db
    Migrations["EF Core migrations"] -. "explicit schema updates" .-> Db
```

The browser uses the Angular development proxy to forward `/api` requests to the API. The worker imports the current StatsBomb competition/season catalogue and available matches, then saves complete event and lineup files one match at a time. It can resume after interruption and is not a continuously running service. There is no live data-source integration, queue, scheduler, authentication service, or production hosting topology in the implemented slice. The selected source, attribution requirements, and blocked additional-provider/hosting decisions are recorded in [PROJECT_DECISIONS.md](./PROJECT_DECISIONS.md).

## Code organization

| Area | Responsibility | Main boundary |
|---|---|---|
| `web/formation-football-web` | Angular fixture browser, competition catalog/detail pages, season overviews, team directory/detail, player search/detail, and match detail routes; fetches catalog and match data and renders loading, empty, and error states. | `src/main.ts` bootstraps the root `App` shell. `app.routes.ts` maps `/`, `/competitions`, `/competitions/:id`, `/seasons/:id`, `/teams`, `/teams/:id`, `/players/:id`, and `/matches/:id`. |
| `src/FormationFootball.Api` | ASP.NET Core minimal API, dependency injection, HTTP error handling, development OpenAPI, and local CORS. | `Program.cs` maps the `/api/v1` GET endpoints. |
| `src/FormationFootball.Application` | Read DTOs, generic page result, and `IFootballQueries` interface. | API depends on the query interface; infrastructure implements it. |
| `src/FormationFootball.Domain` | Canonical football records, audit contract, and match validity rule. | Referenced by infrastructure and the ingestion worker. |
| `src/FormationFootball.Infrastructure` | EF Core model, PostgreSQL provider, query implementation, match cursor codec, and schema migrations. | Implements `IFootballQueries`; referenced by API, worker, and tests. |
| `src/FormationFootball.Ingestion.Worker` | Resumable StatsBomb catalogue, lineup, and event importer. | Executable entry point in `Program.cs`; writes through `FootballDbContext`. |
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

1. The `/` Angular route requests the first competition, season, and match pages when initialized. Competition, season, and player filters are restored from query parameters and updated as selections change; match-detail links and the return link retain them. Changing filters reloads seasons or matches; choosing a competition without a season suppresses the unfiltered match list. Catalog selectors and player search append later pages on demand; player searches debounce input and cancel stale requests. Player results open `/players/:id`, which loads a profile and returns to the preserved search. `/competitions` lists competitions and `/competitions/:id` loads a competition and its seasons; selecting a season opens `/seasons/:id`, which displays available matches grouped by source stage and links back to the filtered fixture browser. `/teams` restores its competition, season, country, and name filters from the URL and queries matching team pages; selecting a team opens `/teams/:id`, which returns to the preserved directory filters. Match links open `/matches/:id`, which fetches the match detail endpoint.
2. The API resolves `IFootballQueries` to `FootballQueries` and uses a scoped `FootballDbContext` configured with Npgsql.
3. Query methods use no-tracking EF Core reads and project entities to application DTOs. Match results include home/away team names and an optional score.
4. Competition, season, and match pages use Base64 cursors with endpoint-specific payloads and stable tie-breakers: `(Name, Id)`, `(StartDate descending, Id)`, and `(KickoffSortUtc, Id)`. The last sort key uses source wall time as a surrogate where UTC is unknown and does not imply a globally exact chronology. Fetching one extra row determines whether to return a next cursor.
5. The match-detail query loads canonical teams and goal/yellow-card `MatchEvent` rows, orders them by minute, and derives player totals. The worker commits each season and each match's complete event and lineup JSON independently; source update timestamps provide resumability. It is not safe for concurrent execution.

## HTTP surface

All implemented endpoints are read-only and use the `/api/v1` prefix.

| Endpoint | Behavior |
|---|---|
| `GET /api/v1/competitions?country={code}&type={type}&active={bool}&pageSize={n}&cursor={token}` | Returns a page of competitions, optionally filtered by exact country code, type, and active flag; ordered by name, then ID. Each result includes `type` and `isActive`. |
| `GET /api/v1/competitions/{id}` | Returns competition details and a relative `seasonsUrl`; returns HTTP 404 problem details when absent. |
| `GET /api/v1/seasons?competitionId={uuid}&status={status}&pageSize={n}&cursor={token}` | Returns a page of seasons, optionally filtered by competition and status (`upcoming`, `active`, `completed`, or `unknown`); ordered by descending start date, then ID. |
| `GET /api/v1/teams?seasonId={uuid}&competitionId={uuid}&country={code}&q={text}&pageSize={n}&cursor={token}` | Returns a page of teams optionally filtered by season participation, competition participation, exact country code, and case-insensitive name substring; ordered by name, then ID. Results include name, short name, and country code. |
| `GET /api/v1/teams/{id}` | Returns canonical team profile fields; returns HTTP 404 problem details when absent. |
| `GET /api/v1/players?q={text}&pageSize={n}&cursor={token}` | Returns a page of players optionally filtered by a case-insensitive display-name substring; ordered by display name, then ID. Results include display name, first/last name, birth date, and nationality code. |
| `GET /api/v1/players/{id}` | Returns canonical player profile fields; returns HTTP 404 problem details when absent. |
| `GET /api/v1/matches?seasonId={uuid}&teamId={uuid}&status={status}&from={timestamp}&to={timestamp}&pageSize={n}&cursor={token}` | Returns a page of matches optionally filtered by season, either participating team, status, and kickoff range. `from` is inclusive; `to` is exclusive. Inputs require ISO 8601 timestamps with explicit offsets and are normalized to UTC. |
| `GET /api/v1/matches/{id}` | Returns one match with canonical team details, optional score, the ordered StatsBomb event timeline, and player totals derived from events; returns HTTP 404 problem details when absent. |
| `GET /api/v1/matches/{id}/events` | Returns the complete imported StatsBomb event array as JSON, or 404 when unavailable. |

All list responses use the shape `{ items, nextCursor }`; `pageSize` defaults to 20 and must be 1–100. Invalid season or match statuses, team IDs, date ranges, active values, page sizes, malformed cursors, or cursors from another endpoint return HTTP 400 problem details. Competition country and type filters use exact matches. Exception handling and status-code pages are enabled. Every response includes `X-Correlation-ID`; valid client values are preserved, while missing or invalid values are replaced with a generated UUID. Development OpenAPI documents each GET operation with a name, summary, description, typed success schema, and relevant 400 or 404 problem response. OpenAPI and permissive-origin CORS for `http://localhost:4200` are enabled only in Development. No authentication or authorization is configured; do not expose this prototype publicly.

## Persisted model

EF Core migrations in `src/FormationFootball.Infrastructure/Migrations` define the current PostgreSQL schema.

| Entity | Current role and relationships |
|---|---|
| `Competition` | Competition catalog record. A competition has seasons through `Season.CompetitionId`. |
| `Season` | Belongs to a competition; has dates covering its available source matches and a status of `upcoming`, `active`, `completed`, or `unknown`. The database checks the status and date range and uniquely indexes `(CompetitionId, Name)`. |
| `Team` | Canonical team record with a stored normalized-name computed column and index. |
| `Player` | Canonical player record with a stored normalized-display-name computed column and index. Player participation/roster relationships are not implemented. |
| `TeamSeason` | Team participation in a season, represented by the composite primary key `(TeamId, SeasonId)` and a `ParticipationState`. |
| `ExternalIdentity` | Source/entity-type/external-ID crosswalk to a canonical ID. `(Source, EntityType, ExternalId)` is unique; `CanonicalId` is generic and is not a foreign key to a specific entity table. |
| `Match` | Belongs to a season and references home and away teams. Status is `scheduled`, `postponed`, `cancelled`, or `finished`; only finished matches have nonnegative scores. The database rejects identical teams and invalid status/score combinations. |
| `MatchEvent` | Goal and yellow-card highlights belonging to a match and team, with an optional player and minute. The model rejects unsupported event types, negative minutes, teams outside the match, and references to missing matches or players. |
| `StatsBombMatchData` | Complete source event and lineup arrays plus the source update timestamp, stored per match as JSONB. |

Foreign-key deletes from seasons, team-season participation, and matches are restricted. `FootballDbContext` validates season and match status rules, validates changed external identities against their declared canonical entity type, prevents deleting a canonical record while an external identity still references it, requires both match teams to have a `TeamSeason` row for the match's season, and prevents deleting a participation row still referenced by matches. Polymorphic and cross-row checks run at the application boundary rather than as database constraints; status rules are also enforced by database check constraints. Entity audit timestamps default to the database current timestamp and are set by `FootballDbContext` during `SaveChanges`/`SaveChangesAsync`.

## Configuration and local runtime

- The API and worker require `ConnectionStrings__Football` (or the matching .NET connection-string configuration key) to reach PostgreSQL. The API fails during startup if it is absent.
- `appsettings.json` contains logging levels and `AllowedHosts`; it does not contain a database connection string.
- `DesignTimeDbContextFactory` supports EF tooling and uses the environment variable when provided, otherwise a local development fallback.
- The Angular proxy at `web/formation-football-web/proxy.conf.json` forwards `/api` to `http://localhost:5186`.
- Apply migrations explicitly before running the worker. See [README.md](./README.md) for local prerequisites, commands, and disposable integration-test setup.

## Current limitations and boundaries

- The UI has fixture-browser, competition catalog/detail, season overview, team directory/detail, player profile, and match detail routes.
- List endpoints paginate; roster-based filters, write/admin APIs, and import-monitor UI are not implemented.
- StatsBomb Open Data is the only supported loader input. The worker requires an explicit `--reject-report` path, stops at the first malformed or inconsistent source record, and writes a versioned JSON report without overwriting an existing file. Previously committed season/match transactions remain; a rerun resumes through source-version checks. Report retention is operator-managed until a retention policy is selected.
- Identity resolution across providers and production ingestion operations remain future work.
- Authentication, production CORS policy, deployment, observability, backup/restore, and release automation are not implemented.
- Representative catalog cursor/filter query plans have been verified against PostgreSQL 17.6 using the migrated composite indexes; the test disables sequential scans to verify index availability and is not a production performance benchmark.
- This document records current behavior; the [phase roadmap](./PHASES.md) tracks the work required to extend and harden it.
