# Development phase plans

The [software design plan](./FormationFootballPlatform_Software_Design_Plan.pdf) remains the target-state source of truth; [ARCHITECTURE.md](./ARCHITECTURE.md) records what is implemented today. This roadmap breaks the design sequence into deliverable increments; estimates and dates require product and team input. Every phase ends with reviewed changes, documented decisions, tests, and a demonstrable outcome. A later phase does not imply the previous one is complete merely because a prototype exists.

## Phase 0 — discovery and decisions

**Status:** Partially decided. The local historical StatsBomb source, its reviewed terms, the project owner's stated permission, identity and kickoff policies, and deferred public/auth behavior are recorded in [PROJECT_DECISIONS.md](./PROJECT_DECISIONS.md). Rights for other users, additional providers, hosting/budget, identity-provider roles, and availability/backup/retention targets remain open.

**Work:** Confirm user journeys, scope, data license and redistribution rights, season naming and timezone conventions, neutral-venue behavior, identity and merge policy, hosting/budget, backup requirements, and public versus authenticated reads. Record material decisions before bringing in real data.

**Exit:** Agreed MVP acceptance criteria, source terms, ownership and prioritized backlog; development and staging environments identified.

## Recent verification

On 2026-12-15, the full .NET suite passed: 46 tests, including all 10 PostgreSQL integration tests, against a fresh disposable local PostgreSQL 17 cluster. Tests used unique schemas and a stubbed source; the temporary cluster was stopped and removed afterward. This does not constitute a production-data or staging validation.

The API UTC range parser has focused coverage for explicit `Z` and numeric offsets, UTC normalization, missing offsets, malformed timestamps, and non-ISO separators. The test-only suite passes 36 tests; the PostgreSQL integration count is 10.

## Phase 1 — canonical foundation

**Status:** Partial: canonical player and team-season entities, source identity crosswalk, normalized-name indexes, audit timestamps, additive migrations, application-boundary identity/participation validation, and the selected season/match status rules are implemented. PostgreSQL integration tests cover migration from empty and prior schemas, constraints, seed replay, validation rules, and cursor ordering. The reviewed idempotent script at [migrations-review.sql](./migrations-review.sql) now includes all seven migrations. Its schema changes replace indexes/constraints and add nullable provenance fields; the script contains no table/column drops or row-level deletes/updates. Applying changes remains an explicit migration release action.

**Work:** Apply reviewed schema changes through an explicit migration release process.

**Exit:** All Volume 1 entities and rules implemented; PostgreSQL integration tests verify constraints and migrations on clean and previous schemas; seed supports a complete competition-to-match demonstration.

## Phase 2 — ingestion and data quality

**Depends on:** Phase 0 source rights and Phase 1 identity/schema decisions.

**Status:** Partial: a resumable StatsBomb Open Data importer loads the catalogue and match event/lineup files locally. A bounded `--dry-run --max-matches N` mode validates the full catalogue and match metadata plus at most N event/lineup pairs, without requiring or accessing a database. The worker requires an explicit `--reject-report` path, stops at the first malformed or inconsistent source record, and writes a versioned JSON report without overwriting an existing report; previously committed season/match transactions remain. Focused tests cover dry-run bounds/no-provider behavior and reject context/report writing; a PostgreSQL integration test verifies a rejected match leaves prior imports intact, resumes successfully, and preserves stored data after a rejected refresh. The source agreement is restricted; public deployment requires the applicable express permission and branding review. Provenance for previous imports is incomplete and operational hardening, retention and rate-limit policies remain open.

**Work:** Select one permitted source and record terms, retention and attribution. Build a separate worker with input validation, source-scoped identity mapping, transactional idempotent upserts, batch/record audit, reject reports, retry/checkpoint behavior and synthetic contract fixtures. Add a dry-run and operator workflow.

**Exit:** Replaying a source batch creates no duplicates and updates mapped records; invalid links and malformed data are reviewable; recovery and rights are verified. The current demo loader is not this pipeline.

## Phase 3 — read API

**Status:** Partial: competition, season, team, player and match list endpoints support stable cursor pagination; competitions filter by country, type and active flag, and competition details link to seasons; seasons filter by competition and status; teams filter by season, competition, country and name and have a profile detail endpoint; players filter by display-name search and have a profile detail endpoint; matches filter by season, team, status, and a half-open UTC kickoff range; match detail reads include canonical teams and score. PostgreSQL cursor/filter/detail tests pass. Each GET operation has named OpenAPI metadata, typed success schemas, and documented 400/404 Problem Details responses; the generated document was runtime-verified. Correlation ID middleware preserves valid client IDs and generates UUIDs for missing or invalid values; unit tests cover those cases and the 64-character boundary. Composite indexes for catalog/season/team/player cursor keys are migrated, alongside existing match and participation indexes. A live PostgreSQL integration test now verifies the representative catalog cursor/filter plans select the intended composite indexes with sequential scans disabled; access policy and consistent validation remain outstanding.

**Work:** Complete validation and correlation IDs. Test indexed query plans and access policy.

HTTP-level contract tests exercise invalid filters, page-size bounds, UTC range handling, missing match resources, and OpenAPI query types with stubbed queries in development and production. Malformed typed query parameters return 400 problem details rather than a development-only server error. These tests do not replace PostgreSQL-backed endpoint or access-policy testing.

**Exit:** Contract and PostgreSQL-backed pagination/filter tests pass, including tied sort keys, invalid input and missing resources. API behavior and examples match the published contract.

## Phase 4 — Angular experience

**Status:** Partial: fixture browser, paginated competition catalog and detail pages, season overviews with source stages, team profiles with historical participation, player highlight totals, match details, and URL-persisted browse filters exist. Browser smoke checks of all eight routes passed at 1280x800 and 390x844 using a temporary local fixture API, with no horizontal overflow. Keyboard checks confirmed that Tab reaches the visible skip link and Enter focuses the main landmark without changing routes; the competition → season → match journey also worked using keyboard navigation. Empty team results and team 404/match 503 alerts rendered as expected. These earlier checks used fixtures; comprehensive runtime integration remains outstanding. The data is historical StatsBomb Open Data with potentially incomplete coverage.

On 2026-12-16, a local Chrome smoke check against the running Angular proxy, API and PostgreSQL covered competition → season → match, team and player profiles, player-search return state, an empty team search, and a missing match at 1280x800 and 390x844. It checked the skip link, horizontal overflow, and shot counts, map locations, team filtering, xG, shots on target and passing totals against one match's imported event feed. An intercepted 503 tested the insights retry path; other requests used the live API. No unhandled browser exceptions were observed. This was a targeted smoke check, not comprehensive accessibility, cross-browser, performance, staging, or production validation.

**Work:** Create an authorized import monitor after Phase 2 and Phase 5 access controls exist.

**Exit:** Users can navigate competition → season → match and browse teams/players, including empty, error and keyboard-only paths. Component tests and a browser smoke test pass at mobile and desktop sizes.

## Phase 5 — release hardening

**Depends on:** Relevant features above and decisions from Phase 0.

**Work:** Implement OIDC/JWT authorization and separate import role, audit and rate limits; secure configuration, database access and deployment; add CI, migrations, observability, readiness, backup/restore drills and rollback runbooks. Establish reproducible performance baselines and dependency/image scanning.

**Exit:** Staging smoke, authorization, security and restore tests pass; reviewed migrations and deployment/recovery notes exist; performance results and remaining risks are recorded. Only then assess production readiness.

## Phase 6 — product extensions and ongoing lifecycle

**Work:** Prioritize roster history, lineups, events and statistics as separate modules; add analytics such as xG or AI only after reliable licensed data and access controls exist. For each module, define its contract, migration, privacy/licensing requirements, evaluation and rollback before development. Continuously maintain dependencies, observe reliability/cost, exercise recovery, gather feedback and retire unused features safely.

**Exit per extension:** Explicit acceptance and evaluation gates pass, data rights are confirmed, operational ownership is assigned, and the feature is monitored after release.
