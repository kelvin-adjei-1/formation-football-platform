# Project decisions

This record contains decisions for the local data-backed vertical slice. It does not authorize a live football provider.

## Data source and licensing

- Historical match data is imported from the competition and match catalogue of [StatsBomb Open Data](https://github.com/statsbomb/open-data); coverage varies by competition and season.
- Source terms reviewed 2026-12-12: [repository README](https://github.com/hudl/open-data/blob/master/README.md) and [Public Data User Agreement](https://github.com/hudl/open-data/blob/master/LICENSE.pdf), last updated 2023-09-08. The reviewed repository head was `4b73468fc5b0f1950f9f66fada70ad3a4f9327cb`; existing imports were not pinned to a commit and their exact source revision and retrieval date are not recorded.
- The agreement describes access for research and analysis, restricts editing, reproduction, redistribution and providing data to third parties, and prohibits commercial exploitation of the data or derived analysis. It permits public sharing of analysis and conclusions subject to its terms, but permission for a public portfolio application displaying source data is not established. Obtain express written permission before public display or distribution of source data; do not assume public access grants redistribution rights. StatsBomb requests registration at its resource centre.
- When publishing analysis, the agreement requires the StatsBomb brand logo; the README also requests attribution to StatsBomb and links to the [Media Pack](https://statsbomb.com/media-pack/). Existing text attribution alone does not establish compliance for published analysis.
- Existing mappings use the `statsbomb-open-data` namespace: competition, team, player and match IDs come from their StatsBomb IDs; season identities combine competition and season IDs (the original World Cup sample preserves a legacy canonical UUID). Match `last_updated` plus local mapping version is stored for resumability; this is not a recorded repository revision, data specification version, or retrieval date.
- Imported fields currently include competition/season names, match teams, scores, dates and stage, team/player names and available country codes. Full event and lineup JSON is stored in the local database; the existing event endpoint can return raw data, so it must not be exposed publicly without permission. Competition rules, official table positions, and promotion/relegation are not established by these fields.
- Season views group matches by StatsBomb `competition_stage.name`; missing names are labeled unavailable. Team participation is taken from match participants, with up to ten recent matches ordered by the existing kickoff sort key. Player highlight totals count imported goal and yellow-card events and distinct matches containing those events; they are neither appearances nor complete statistics. Matches without imported events do not contribute. The projection uses existing provider-scoped identities and database rows; no additional provider or downloaded asset is introduced.
- For future match-data downloads, store the UTC retrieval time and the match catalogue's `metadata.data_version` when present alongside the existing source-scoped match identity and source-update/mapping version. These nullable fields remain unknown for earlier imports; a Git revision and separate catalogue retrieval dates are not captured. A refresh records the new retrieval, not the original import date.
- The project owner confirmed in this session that they have written permission covering their intended local and public app use. The permission itself was not inspected; it does not change the standard agreement or establish rights for other users. Verify the permission's scope, branding requirements and deployment conditions before publishing.
- The UI must identify the data as historical StatsBomb Open Data, not as live scores or a live feed.
- The importer removes only the fixed legacy synthetic demo records from earlier versions and uses StatsBomb source identities for imported records.
- `ZZ` is used as the required two-letter competition country-code placeholder when the source specifies a multinational region or an unmapped country; team country codes are preserved where available.
- This source selection does not authorize a real-time or licensed football feed; any additional source requires its rights, attribution, redistribution, retention, and rate limits to be documented.

## MVP scope and audience

- MVP reads are competition, season, team, player, and match catalog/detail data.
- The initial audience is local demonstration and development use only.
- The prototype is read-only from HTTP clients and has no public production endpoint.
- Authentication, authorization, import roles, and public deployment are deferred to release hardening.
- Lineup-based roster history, complete statistics, analytics, and real-time updates remain future work; imported match events support only the limited highlight projections described above.

## Canonical identity and domain policy

- Canonical IDs are application UUIDs derived deterministically from the source and external ID.
- `ExternalIdentity` is source/entity-type/external-ID scoped. StatsBomb season identities include both competition and season IDs because season IDs are reused across competitions.
- Seeded team-season relationships and match participants must remain internally consistent.
- Season date ranges describe available source matches, not necessarily the complete season.
- Known UTC kickoff values are rendered in the browser's local timezone. StatsBomb source dates and times are shown without claiming a timezone when UTC cannot be established.
- Season statuses are `upcoming`, `active`, `completed`, or `unknown`; source competition active status can also be unknown.
- Match statuses are `scheduled`, `postponed`, `cancelled`, or `finished`; only finished matches may have scores.
- Neutral-venue support is not implemented.
- Cross-provider merge and precedence policies remain undefined; do not merge records by similar names.

## Hosting and operations

- The current target is local development with PostgreSQL, ASP.NET Core, and Angular.
- No cloud platform, region, domain, certificate, monthly budget, or deployment topology is selected.
- No uptime, recovery objective, backup schedule, retention period, audit sink, or production log destination is committed.
- Disposable PostgreSQL databases are appropriate for local demos and integration tests.
- Production hosting and restoration procedures remain blocked by deployment decisions.

## Security and configuration

- Database credentials must come from environment variables or another secret store; they must not be committed.
- The local API and OpenAPI document are intended for development only.
- CORS is limited to `http://localhost:4200` in Development.
- No public audience or OIDC provider is selected; authentication and authorization are not implemented.

## Release dependencies

The following work is blocked until external decisions are made:

1. Selecting and licensing any additional live or paid football provider.
2. Selecting a hosting platform, environment topology, domain, and budget.
3. Selecting an identity provider and defining public/import access roles.
4. Setting availability, backup, retention, audit, and observability targets.
