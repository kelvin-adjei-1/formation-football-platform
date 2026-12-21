# Formation Football Platform

Local-first football data foundation based on [the software design plan](./FormationFootballPlatform_Software_Design_Plan.pdf).

## What is implemented

**Source-rights warning:** StatsBomb's [Public Data User Agreement](https://github.com/hudl/open-data/blob/master/LICENSE.pdf) restricts reproducing, modifying, distributing or providing its data to third parties and prohibits commercial exploitation. Its permission for a public portfolio application displaying source data is not established. Keep the existing API and database local; do not publish the data or raw event endpoint without express permission. Before further use, review the [source decision](./PROJECT_DECISIONS.md) and obtain clarification as needed. Published analysis requires StatsBomb branding under the agreement.

This is the first **vertical-slice MVP**, not all of Volume 1: StatsBomb Open Data competition, season, team, player, participation, source-identity, fixture and match-event records; a PostgreSQL schema and migrations; a resumable data importer; read-only ASP.NET Core endpoints; and an Angular fixture browser, competition catalog/detail pages, filtered team directory with team profiles, debounced player search with player profiles, and routed match details with an event timeline and player totals derived from events. Competition, season and player filters are persisted in the URL and retained when returning from match details; team-directory filters are also URL-backed.

On the match centre, clear fixture filters or a player search with the respective clear controls. Match details link to team and player profiles, and the timeline can be filtered to goals or cards.

When the complete event file is available, match details also show a filterable shot map and team comparisons for shots, shots on target, expected goals and completed passes. The map uses StatsBomb's attacking-direction coordinates; shot details remain available as text, and shots without valid locations are counted but not plotted. Shootouts are excluded. Expected goals are shown only when every shot for a team has an xG value. These views use source team names and the imported event data, which may have incomplete coverage.

Browse **Competitions** to open a season overview with available matches grouped by their source stage. Team profiles show historical participation and up to ten recent available matches. Player profiles show counts of imported goal and yellow-card highlights and matches containing those highlights; matches whose events have not been imported do not contribute, and these counts are not career totals or appearances. Coverage may be incomplete. Source match dates bound the available data, not necessarily the actual season.

The source does not establish a complete competition format, groups, bracket order, tie legs, shootout outcomes, official standings, or promotion/relegation rules. Consequently the season view does not infer a table, bracket, or promotion/relegation. Player squad membership, shirt number, minutes and current-team information are not provided by these projections. Existing Twemoji flags and neutral placeholders are reused; no new assets are included.

The loader imports every competition and season in the current StatsBomb catalogue and their listed matches. It then downloads each match's complete event and lineup JSON, stores both in PostgreSQL, and projects goals and yellow cards into the timeline. Coverage varies by season and can consist of selected matches rather than complete seasons. Importing the complete dataset requires substantial time, network traffic (approximately 12 GiB uncompressed), and database space. Season dates describe the first and last **available matches**, not necessarily the actual season bounds. Competition and season status are unknown when not supplied by the source; `ZZ` means the competition country is unavailable or multinational.

The worker commits each season and each match separately. Re-run it after interruption: matching `last_updated` values skip previously imported event and lineup files. Use `--refresh-events` to re-download them when necessary; upstream corrections do not always change the metadata timestamp. Do not run multiple workers against the same database. Existing fixture links from the original sample are preserved. Source kickoff dates and times have no supplied time zone, so they are displayed as source times instead of being presented as UTC; previously verified UTC times retain local-browser rendering. StatsBomb's README permits use for research projects and genuine interest in football analytics. When publishing, sharing, or distributing analysis based on this data, state StatsBomb as the source and use the logo from its [Media Pack](https://statsbomb.com/media-pack/). `FootballDbContext` validates external identity targets and match/team-season participation when saving through the application; these polymorphic cross-row checks are not database constraints and do not protect writes that bypass the application. Admin/import APIs, authentication, deployment hardening and the rest of the design are not yet implemented. Do not expose this prototype publicly or use it for production data.

Newly downloaded event/lineup pairs record their UTC retrieval time and the source match's data specification version when supplied. Existing rows remain unknown until refreshed; a refresh records the new download time. Catalogue retrieval dates and exact source Git revisions are not recorded, including for previous imports. Source IDs remain scoped to StatsBomb. See [source decisions](./PROJECT_DECISIONS.md) for mappings and restrictions.

See [architecture](./ARCHITECTURE.md) for the implemented system structure and [phase plans](./PHASES.md) for remaining work and release gates.

The selected source and its terms are recorded in [PROJECT_DECISIONS.md](./PROJECT_DECISIONS.md). This uses historical open data, not a live feed.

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

2. From this directory, apply the migration explicitly. The existing importer is shown below for reference; review the source-rights warning and confirm your intended use with StatsBomb before running it. It requires an internet connection and significant storage:

   ```powershell
   dotnet restore FormationFootballPlatform.sln
   dotnet ef database update --project src\FormationFootball.Infrastructure --startup-project src\FormationFootball.Infrastructure
   dotnet run --project src\FormationFootball.Ingestion.Worker -- --reject-report import-rejects.json
   ```

   The catalogue is imported first, followed by match data. Progress is printed per match. Ctrl+C stops the importer; rerunning the same command resumes it. Every run requires `--reject-report <path>`. If source data is malformed or inconsistent, the importer stops at the first rejected record and writes a structured JSON report without overwriting an existing file at that path. Already committed season or match transactions are retained; reruns use source versions to resume. Keep or remove reports according to your local retention needs.

   `dotnet run --project src\FormationFootball.Ingestion.Worker -- --max-matches 0 --reject-report catalogue-rejects.json` imports the catalogue only; `--max-matches 10` processes at most ten pending event/lineup files per run. Add `--refresh-events` to refresh already imported match files. Match timelines identify event data that has not yet been imported.

   To validate source data without a database connection or writes, use `dotnet run --project src\FormationFootball.Ingestion.Worker -- --dry-run --max-matches 10 --reject-report dry-run-rejects.json`. Dry-run always downloads and validates the catalogue and match lists, then downloads event/lineup files for at most the specified number of matches. `--dry-run --max-matches 0` checks only the catalogue and match metadata. The match limit is required to bound network use; `--refresh-events` cannot be combined with dry-run.

   Review migration SQL with `dotnet ef migrations script --project src\FormationFootball.Infrastructure --startup-project src\FormationFootball.Infrastructure` before deploying it.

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
- `GET /api/v1/seasons?competitionId=<uuid>&status=active&pageSize=100&cursor=<cursor>`: seasons optionally filtered by competition and status (`upcoming`, `active`, `completed`, or `unknown`), ordered by descending start date and ID. The response includes each season's status.
- `GET /api/v1/seasons/<uuid>`: season and competition details with available matches grouped by source stage; missing stages are labeled unavailable.
- `GET /api/v1/teams?seasonId=<uuid>&competitionId=<uuid>&country=GB&q=city&pageSize=20&cursor=<cursor>`: teams optionally filtered by season participation, competition participation, exact country code, and case-insensitive name substring; ordered by name and ID. Search text is trimmed. Results include name, short name and country code.
- `GET /api/v1/teams/<uuid>`: one team's canonical profile fields; a missing team returns HTTP 404 problem details.
- `GET /api/v1/teams/<uuid>/history`: available historical competition/season participations and up to ten recent matches.
- `GET /api/v1/players?q=alex&pageSize=20&cursor=<cursor>`: players optionally filtered by a trimmed, case-insensitive display-name substring; ordered by display name and ID. Results include display name, first/last name, birth date and nationality code. Roster-based filters are not available until that relationship is implemented.
- `GET /api/v1/players/<uuid>`: one player's canonical profile fields; a missing player returns HTTP 404 problem details.
- `GET /api/v1/players/<uuid>/highlights`: recorded goal and yellow-card events and distinct matches with those highlights, not appearances or complete totals.
- `GET /api/v1/matches?seasonId=<uuid>&teamId=<uuid>&status=finished&from=<timestamp>&to=<timestamp>&pageSize=20&cursor=<cursor>`: fixtures optionally filtered by season, either participating team, status (`scheduled`, `postponed`, `cancelled`, or `finished`), and UTC kickoff time. `from` is inclusive and `to` is exclusive; timestamps must be ISO 8601 with an explicit UTC offset. A UTC date filter excludes matches whose UTC kickoff is unknown. Results are ordered by UTC kickoff when known, otherwise by source date/time as a sorting key, then ID; this is not a globally precise chronological ordering across time zones.
- `GET /api/v1/matches/<uuid>`: one match with canonical home/away teams, optional score, an ordered event timeline, and player totals derived from those events; a missing match returns HTTP 404 problem details.
- `GET /api/v1/matches/<uuid>/events`: the complete imported StatsBomb event array as JSON, or HTTP 404 if the file is not yet imported.

Match list and detail responses include each team's name and nullable `countryCode`.

All list endpoints return `{ "items": [...], "nextCursor": "..." }`; `pageSize` defaults to 20 and must be 1–100. Pass `nextCursor` to retrieve the following page; a null cursor means the last page. Invalid season or match statuses, team IDs, date ranges, active values, page sizes, and malformed or wrong-endpoint cursors return HTTP 400 problem details. Competition country and type filters and team country filters use exact matches. Team and player search filters use trimmed, case-insensitive name substrings. Data is read-only; there are no admin endpoints. These preliminary contracts are not yet the full design-plan API.

Every API response includes `X-Correlation-ID`. Clients may provide a non-empty, control-character-free ID up to 64 characters; otherwise the API generates a UUID. Use the response header to correlate logs and support requests.

Malformed UUID and numeric query parameters return HTTP 400 problem details in both development and production. Match range timestamps require `YYYY-MM-DDTHH:mm`, optional `:ss` and fractional seconds (up to seven digits), followed by `Z` or an explicit `±HH:mm` offset.

The current match statuses are `scheduled`, `postponed`, `cancelled`, and `finished`; only finished matches carry nonnegative scores. Season statuses are `upcoming`, `active`, `completed`, and `unknown`. Imported data is attributed in the UI to [StatsBomb Open Data](https://github.com/statsbomb/open-data).

National-team flags shown in the fixture list, match details, team directory and profiles are unmodified [Twemoji graphics](https://github.com/twitter/twemoji), copyright Twitter, Inc. and other contributors, licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). They are country flags, not official team crests.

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

Each test creates and removes its own uniquely named schema. The tests exercise migrations, database constraints, application-boundary referential validation, and importer interruption/replay using a stubbed StatsBomb source; they fail if the connection string is missing or names a different database. Contract tests, accessible browser flows, CI and operational validation are still required before release; see the phase plans.
