# Project decisions

This record contains decisions for the local data-backed vertical slice. It does not select or authorize a live football provider.

## Data source and licensing

- Historical match data is imported from the competition and match catalogue of [StatsBomb Open Data](https://github.com/statsbomb/open-data); coverage varies by competition and season.
- StatsBomb's repository README says the data is freely available for research projects and genuine interest in football analytics. If research, analysis, or insights based on it are published, shared, or distributed, state StatsBomb as the source and use its logo from the [Media Pack](https://statsbomb.com/media-pack/).
- The UI must identify the data as historical StatsBomb Open Data, not as live scores or a live feed.
- The importer removes only the fixed legacy synthetic demo records from earlier versions and uses StatsBomb source identities for imported records.
- `ZZ` is used as the required two-letter competition country-code placeholder when the source specifies a multinational region or an unmapped country; team country codes are preserved where available.
- This source selection does not authorize a real-time or licensed football feed; any additional source requires its rights, attribution, redistribution, retention, and rate limits to be documented.

## MVP scope and audience

- MVP reads are competition, season, team, player, and match catalog/detail data.
- The initial audience is local demonstration and development use only.
- The prototype is read-only from HTTP clients and has no public production endpoint.
- Authentication, authorization, import roles, and public deployment are deferred to release hardening.
- Roster history, lineups, events, statistics, analytics, and real-time updates are separate future modules.

## Canonical identity and domain policy

- Canonical IDs are application UUIDs derived deterministically from the source and external ID.
- `ExternalIdentity` is source/entity-type/external-ID scoped. StatsBomb season identities include both competition and season IDs because season IDs are reused across competitions.
- Seeded team-season relationships and match participants must remain internally consistent.
- Season date ranges describe available source matches, not necessarily the complete season.
- Known UTC kickoff values are rendered in the browser's local timezone. StatsBomb source dates and times are shown without claiming a timezone when UTC cannot be established.
- Season statuses are `upcoming`, `active`, `completed`, or `unknown`; source competition active status can also be unknown.
- Match statuses are `scheduled`, `postponed`, `cancelled`, or `finished`; only finished matches may have scores.
- Neutral-venue support is not implemented.
- A real provider-specific merge or precedence policy is blocked until a provider is selected.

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
