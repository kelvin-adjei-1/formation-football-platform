# Development phase plans

The [software design plan](./FormationFootballPlatform_Software_Design_Plan.pdf) remains the target-state source of truth; [ARCHITECTURE.md](./ARCHITECTURE.md) records what is implemented today. This roadmap breaks the design sequence into deliverable increments; estimates and dates require product and team input. Every phase ends with reviewed changes, documented decisions, tests, and a demonstrable outcome. A later phase does not imply the previous one is complete merely because a prototype exists.

## Phase 0 — discovery and decisions

**Status:** Partially decided. The synthetic-only MVP scope, local audience, UTC/kickoff policy, canonical status rules, neutral-venue non-support, synthetic identity policy, and deferred public/auth/import behavior are recorded in [PROJECT_DECISIONS.md](./PROJECT_DECISIONS.md). Live-provider rights, provider selection, hosting/budget, identity-provider roles, and availability/backup/retention targets remain open.

**Work:** Confirm user journeys, scope, data license and redistribution rights, season naming and timezone conventions, neutral-venue behavior, identity and merge policy, hosting/budget, backup requirements, and public versus authenticated reads. Record material decisions before bringing in real data.

**Exit:** Agreed MVP acceptance criteria, source terms, ownership and prioritized backlog; development and staging environments identified.

## Phase 1 — canonical foundation

**Status:** Partial: canonical player and team-season entities, source identity crosswalk, normalized-name indexes, audit timestamps, additive migrations, application-boundary identity/participation validation, and the selected season/match status rules are implemented. PostgreSQL integration tests cover migration from empty and prior schemas, constraints, seed replay, validation rules, and cursor ordering. An idempotent full migration script has been generated at `migrations-review.sql` for review.

**Work:** Continue reviewing generated migration SQL and applying schema changes through an explicit migration release process.

**Exit:** All Volume 1 entities and rules implemented; PostgreSQL integration tests verify constraints and migrations on clean and previous schemas; seed supports a complete competition-to-match demonstration.

## Phase 2 — ingestion and data quality

**Depends on:** Phase 0 source rights and Phase 1 identity/schema decisions.

**Status:** Blocked on provider selection. A real feed, its license, attribution/redistribution terms, rate limits, and retention policy have not been selected. The project remains synthetic-only and must not assume or connect an external provider. Source-independent synthetic contract fixtures and the existing demo loader can continue, but they are not a production ingestion pipeline.

**Work:** Select one permitted source and record terms, retention and attribution. Build a separate worker with input validation, source-scoped identity mapping, transactional idempotent upserts, batch/record audit, reject reports, retry/checkpoint behavior and synthetic contract fixtures. Add a dry-run and operator workflow.

**Exit:** Replaying a source batch creates no duplicates and updates mapped records; invalid links and malformed data are reviewable; recovery and rights are verified. The current demo loader is not this pipeline.

## Phase 3 — read API

**Status:** Partial: competition, season, team, player and match list endpoints support stable cursor pagination; competitions filter by country, type and active flag, and competition details link to seasons; seasons filter by competition and status; teams filter by season, competition, country and name and have a profile detail endpoint; players filter by display-name search and have a profile detail endpoint; matches filter by season, team, status, and a half-open UTC kickoff range; match detail reads include canonical teams and score. PostgreSQL cursor/filter/detail tests pass. Each GET operation has named OpenAPI metadata, typed success schemas, and documented 400/404 Problem Details responses; the generated document was runtime-verified. The API preserves or generates `X-Correlation-ID` for every response. Composite indexes for catalog/season/team/player cursor keys are migrated, alongside existing match and participation indexes. Live indexed query-plan verification, access policy, and consistent validation remain outstanding.

**Work:** Complete validation and correlation IDs. Test indexed query plans and access policy.

**Exit:** Contract and PostgreSQL-backed pagination/filter tests pass, including tied sort keys, invalid input and missing resources. API behavior and examples match the published contract.

## Phase 4 — Angular experience

**Status:** Partial: fixture browser, paginated competition catalog and detail pages, filtered and paginated team directory with routed profiles, debounced player search with routed player profiles, routed match details, and URL-persisted browse filters exist. Every route provides a skip-to-main-content link, a non-tabbable main landmark for skip-link focus, visible keyboard focus styles, and mobile layouts with touch-sized controls. Synthetic browser validation passed at 1280x800 and 390x844 for the match centre, competition directory, team directory, player profile, and match detail using the disposable database; the first Tab reached the skip link and Enter moved focus to `<main>`. The 390px views had no horizontal overflow. Loading, empty, 503, and 404 states were observed; 503 and not-found states rendered accessible alerts. Loading/empty competition and team-directory checks are covered by component tests, while competition, team, player, and match detail behavior has routed component coverage. A final repeatable browser pass for all detail routes and keyboard-only sequence remained blocked by a browser automation connection timeout. A real provider is not used.

**Work:** Complete keyboard-only and responsive browser validation, and create an authorized import monitor after Phase 2 and Phase 5 access controls exist.

**Exit:** Users can navigate competition → season → match and browse teams/players, including empty, error and keyboard-only paths. Component tests and a browser smoke test pass at mobile and desktop sizes.

## Phase 5 — release hardening

**Depends on:** Relevant features above and decisions from Phase 0.

**Work:** Implement OIDC/JWT authorization and separate import role, audit and rate limits; secure configuration, database access and deployment; add CI, migrations, observability, readiness, backup/restore drills and rollback runbooks. Establish reproducible performance baselines and dependency/image scanning.

**Exit:** Staging smoke, authorization, security and restore tests pass; reviewed migrations and deployment/recovery notes exist; performance results and remaining risks are recorded. Only then assess production readiness.

## Phase 6 — product extensions and ongoing lifecycle

**Work:** Prioritize roster history, lineups, events and statistics as separate modules; add analytics such as xG or AI only after reliable licensed data and access controls exist. For each module, define its contract, migration, privacy/licensing requirements, evaluation and rollback before development. Continuously maintain dependencies, observe reliability/cost, exercise recovery, gather feedback and retire unused features safely.

**Exit per extension:** Explicit acceptance and evaluation gates pass, data rights are confirmed, operational ownership is assigned, and the feature is monitored after release.
