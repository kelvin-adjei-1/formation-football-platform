# Project decisions

This record contains decisions that can be made for the synthetic-data vertical slice. It deliberately does not assume a live football provider or establish external rights.

## Data source and licensing

- The only data source is the fixed synthetic dataset inserted by `FormationFootball.Ingestion.Worker`.
- Do not connect a real-time or licensed football feed until a provider has been selected and rights, attribution, redistribution, retention, and rate limits are documented.
- The synthetic loader must not be described or presented as evidence of live data coverage.
- Importing a real provider remains blocked on provider selection and approval.

## MVP scope and audience

- MVP reads are competition, season, team, player, and match catalog/detail data.
- The initial audience is local demonstration and development use only.
- The prototype is read-only from HTTP clients and has no public production endpoint.
- Authentication, authorization, import roles, and public deployment are deferred to release hardening.
- Roster history, lineups, events, statistics, analytics, and real-time updates are separate future modules.

## Canonical identity and domain policy

- Canonical IDs are application UUIDs.
- Synthetic records use fixed IDs for repeatable local demonstrations.
- `ExternalIdentity` is source/entity-type/external-ID scoped. Provider-specific identity mapping must not reuse synthetic identities.
- Seeded team-season relationships and match participants must remain internally consistent.
- Seasons use UTC-independent calendar dates and names supplied by the canonical model.
- Kickoff values are stored as UTC `DateTime` values and rendered in the browser's local timezone.
- Season statuses are `upcoming`, `active`, or `completed`.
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

1. Selecting and licensing a real football provider.
2. Selecting a hosting platform, environment topology, domain, and budget.
3. Selecting an identity provider and defining public/import access roles.
4. Setting availability, backup, retention, audit, and observability targets.
