CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261129164833_InitialFoundation') THEN
    CREATE TABLE "Competitions" (
        "Id" uuid NOT NULL,
        "Name" character varying(200) NOT NULL,
        "CountryCode" character varying(2) NOT NULL,
        CONSTRAINT "PK_Competitions" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261129164833_InitialFoundation') THEN
    CREATE TABLE "Teams" (
        "Id" uuid NOT NULL,
        "Name" character varying(200) NOT NULL,
        CONSTRAINT "PK_Teams" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261129164833_InitialFoundation') THEN
    CREATE TABLE "Seasons" (
        "Id" uuid NOT NULL,
        "CompetitionId" uuid NOT NULL,
        "Name" character varying(100) NOT NULL,
        "StartDate" date NOT NULL,
        "EndDate" date NOT NULL,
        CONSTRAINT "PK_Seasons" PRIMARY KEY ("Id"),
        CONSTRAINT ck_season_dates CHECK ("StartDate" <= "EndDate"),
        CONSTRAINT "FK_Seasons_Competitions_CompetitionId" FOREIGN KEY ("CompetitionId") REFERENCES "Competitions" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261129164833_InitialFoundation') THEN
    CREATE TABLE "Matches" (
        "Id" uuid NOT NULL,
        "SeasonId" uuid NOT NULL,
        "HomeTeamId" uuid NOT NULL,
        "AwayTeamId" uuid NOT NULL,
        "KickoffUtc" timestamp with time zone NOT NULL,
        "Status" character varying(20) NOT NULL,
        "HomeScore" integer,
        "AwayScore" integer,
        CONSTRAINT "PK_Matches" PRIMARY KEY ("Id"),
        CONSTRAINT ck_match_distinct_teams CHECK ("HomeTeamId" <> "AwayTeamId"),
        CONSTRAINT ck_match_score CHECK (("Status" = 'scheduled' AND "HomeScore" IS NULL AND "AwayScore" IS NULL) OR ("Status" = 'finished' AND "HomeScore" IS NOT NULL AND "AwayScore" IS NOT NULL AND "HomeScore" >= 0 AND "AwayScore" >= 0)),
        CONSTRAINT "FK_Matches_Seasons_SeasonId" FOREIGN KEY ("SeasonId") REFERENCES "Seasons" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_Matches_Teams_AwayTeamId" FOREIGN KEY ("AwayTeamId") REFERENCES "Teams" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_Matches_Teams_HomeTeamId" FOREIGN KEY ("HomeTeamId") REFERENCES "Teams" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261129164833_InitialFoundation') THEN
    CREATE INDEX "IX_Matches_AwayTeamId" ON "Matches" ("AwayTeamId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261129164833_InitialFoundation') THEN
    CREATE INDEX "IX_Matches_HomeTeamId" ON "Matches" ("HomeTeamId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261129164833_InitialFoundation') THEN
    CREATE INDEX "IX_Matches_KickoffUtc_Id" ON "Matches" ("KickoffUtc", "Id");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261129164833_InitialFoundation') THEN
    CREATE INDEX "IX_Matches_SeasonId_KickoffUtc_Id" ON "Matches" ("SeasonId", "KickoffUtc", "Id");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261129164833_InitialFoundation') THEN
    CREATE INDEX "IX_Seasons_CompetitionId" ON "Seasons" ("CompetitionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261129164833_InitialFoundation') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261129164833_InitialFoundation', '10.0.10');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    DROP INDEX "IX_Seasons_CompetitionId";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    DROP INDEX "IX_Matches_AwayTeamId";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    DROP INDEX "IX_Matches_HomeTeamId";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    ALTER TABLE "Teams" ADD "CountryCode" character varying(2);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    ALTER TABLE "Teams" ADD "CreatedAtUtc" timestamp with time zone NOT NULL DEFAULT (CURRENT_TIMESTAMP);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    ALTER TABLE "Teams" ADD "ShortName" character varying(100);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    ALTER TABLE "Teams" ADD "UpdatedAtUtc" timestamp with time zone NOT NULL DEFAULT (CURRENT_TIMESTAMP);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    ALTER TABLE "Seasons" ADD "CreatedAtUtc" timestamp with time zone NOT NULL DEFAULT (CURRENT_TIMESTAMP);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    ALTER TABLE "Seasons" ADD "Status" character varying(20) NOT NULL DEFAULT 'active';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    ALTER TABLE "Seasons" ADD "UpdatedAtUtc" timestamp with time zone NOT NULL DEFAULT (CURRENT_TIMESTAMP);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    ALTER TABLE "Matches" ADD "CreatedAtUtc" timestamp with time zone NOT NULL DEFAULT (CURRENT_TIMESTAMP);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    ALTER TABLE "Matches" ADD "Round" character varying(100);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    ALTER TABLE "Matches" ADD "UpdatedAtUtc" timestamp with time zone NOT NULL DEFAULT (CURRENT_TIMESTAMP);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    ALTER TABLE "Competitions" ADD "CreatedAtUtc" timestamp with time zone NOT NULL DEFAULT (CURRENT_TIMESTAMP);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    ALTER TABLE "Competitions" ADD "Gender" character varying(20);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    ALTER TABLE "Competitions" ADD "IsActive" boolean NOT NULL DEFAULT TRUE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    ALTER TABLE "Competitions" ADD "ShortName" character varying(50);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    ALTER TABLE "Competitions" ADD "Type" character varying(50);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    ALTER TABLE "Competitions" ADD "UpdatedAtUtc" timestamp with time zone NOT NULL DEFAULT (CURRENT_TIMESTAMP);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    ALTER TABLE "Teams" ADD "NormalizedName" text GENERATED ALWAYS AS (lower(btrim("Name"))) STORED NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    CREATE TABLE "ExternalIdentities" (
        "Id" uuid NOT NULL,
        "Source" character varying(100) NOT NULL,
        "EntityType" character varying(50) NOT NULL,
        "ExternalId" character varying(200) NOT NULL,
        "CanonicalId" uuid NOT NULL,
        "CreatedAtUtc" timestamp with time zone NOT NULL DEFAULT (CURRENT_TIMESTAMP),
        "UpdatedAtUtc" timestamp with time zone NOT NULL DEFAULT (CURRENT_TIMESTAMP),
        CONSTRAINT "PK_ExternalIdentities" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    CREATE TABLE "Players" (
        "Id" uuid NOT NULL,
        "DisplayName" character varying(200) NOT NULL,
        "NormalizedDisplayName" text GENERATED ALWAYS AS (lower(btrim("DisplayName"))) STORED NOT NULL,
        "FirstName" character varying(100),
        "LastName" character varying(100),
        "BirthDate" date,
        "NationalityCode" character varying(2),
        "CreatedAtUtc" timestamp with time zone NOT NULL DEFAULT (CURRENT_TIMESTAMP),
        "UpdatedAtUtc" timestamp with time zone NOT NULL DEFAULT (CURRENT_TIMESTAMP),
        CONSTRAINT "PK_Players" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    CREATE TABLE "TeamSeasons" (
        "TeamId" uuid NOT NULL,
        "SeasonId" uuid NOT NULL,
        "ParticipationState" character varying(20) NOT NULL,
        "CreatedAtUtc" timestamp with time zone NOT NULL DEFAULT (CURRENT_TIMESTAMP),
        "UpdatedAtUtc" timestamp with time zone NOT NULL DEFAULT (CURRENT_TIMESTAMP),
        CONSTRAINT "PK_TeamSeasons" PRIMARY KEY ("TeamId", "SeasonId"),
        CONSTRAINT "FK_TeamSeasons_Seasons_SeasonId" FOREIGN KEY ("SeasonId") REFERENCES "Seasons" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_TeamSeasons_Teams_TeamId" FOREIGN KEY ("TeamId") REFERENCES "Teams" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    CREATE INDEX "IX_Teams_NormalizedName" ON "Teams" ("NormalizedName");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    CREATE UNIQUE INDEX "IX_Seasons_CompetitionId_Name" ON "Seasons" ("CompetitionId", "Name");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    CREATE INDEX "IX_Matches_AwayTeamId_KickoffUtc" ON "Matches" ("AwayTeamId", "KickoffUtc");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    CREATE INDEX "IX_Matches_HomeTeamId_KickoffUtc" ON "Matches" ("HomeTeamId", "KickoffUtc");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    CREATE INDEX "IX_Competitions_CountryCode_Type_IsActive" ON "Competitions" ("CountryCode", "Type", "IsActive");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    CREATE INDEX "IX_ExternalIdentities_EntityType_CanonicalId" ON "ExternalIdentities" ("EntityType", "CanonicalId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    CREATE UNIQUE INDEX "IX_ExternalIdentities_Source_EntityType_ExternalId" ON "ExternalIdentities" ("Source", "EntityType", "ExternalId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    CREATE INDEX "IX_Players_NormalizedDisplayName" ON "Players" ("NormalizedDisplayName");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    CREATE INDEX "IX_TeamSeasons_SeasonId" ON "TeamSeasons" ("SeasonId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202171042_Volume1CanonicalFoundation') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261202171042_Volume1CanonicalFoundation', '10.0.10');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203082846_ExplicitSeasonAndMatchStatuses') THEN
    ALTER TABLE "Matches" DROP CONSTRAINT ck_match_score;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203082846_ExplicitSeasonAndMatchStatuses') THEN
    ALTER TABLE "Seasons" ADD CONSTRAINT ck_season_status CHECK ("Status" IN ('upcoming', 'active', 'completed'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203082846_ExplicitSeasonAndMatchStatuses') THEN
    ALTER TABLE "Matches" ADD CONSTRAINT ck_match_score CHECK (("Status" IN ('scheduled', 'postponed', 'cancelled') AND "HomeScore" IS NULL AND "AwayScore" IS NULL) OR ("Status" = 'finished' AND "HomeScore" IS NOT NULL AND "AwayScore" IS NOT NULL AND "HomeScore" >= 0 AND "AwayScore" >= 0));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203082846_ExplicitSeasonAndMatchStatuses') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261203082846_ExplicitSeasonAndMatchStatuses', '10.0.10');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203233317_ReadApiCursorIndexes') THEN
    CREATE INDEX "IX_Teams_CountryCode_Name_Id" ON "Teams" ("CountryCode", "Name", "Id");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203233317_ReadApiCursorIndexes') THEN
    CREATE INDEX "IX_Teams_Name_Id" ON "Teams" ("Name", "Id");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203233317_ReadApiCursorIndexes') THEN
    CREATE INDEX "IX_Seasons_CompetitionId_Status_StartDate_Id" ON "Seasons" ("CompetitionId", "Status", "StartDate", "Id");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203233317_ReadApiCursorIndexes') THEN
    CREATE INDEX "IX_Players_DisplayName_Id" ON "Players" ("DisplayName", "Id");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203233317_ReadApiCursorIndexes') THEN
    CREATE INDEX "IX_Competitions_Name_Id" ON "Competitions" ("Name", "Id");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203233317_ReadApiCursorIndexes') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261203233317_ReadApiCursorIndexes', '10.0.10');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211002801_DecemberMatchCentreEvents') THEN
    CREATE TABLE "MatchEvents" (
        "Id" uuid NOT NULL,
        "MatchId" uuid NOT NULL,
        "TeamId" uuid NOT NULL,
        "PlayerId" uuid,
        "Minute" integer NOT NULL,
        "Type" character varying(30) NOT NULL,
        "Detail" character varying(200),
        "CreatedAtUtc" timestamp with time zone NOT NULL DEFAULT (CURRENT_TIMESTAMP),
        "UpdatedAtUtc" timestamp with time zone NOT NULL DEFAULT (CURRENT_TIMESTAMP),
        CONSTRAINT "PK_MatchEvents" PRIMARY KEY ("Id"),
        CONSTRAINT ck_match_event_minute CHECK ("Minute" >= 0 AND "Minute" <= 130),
        CONSTRAINT ck_match_event_type CHECK ("Type" IN ('goal', 'yellow_card')),
        CONSTRAINT "FK_MatchEvents_Matches_MatchId" FOREIGN KEY ("MatchId") REFERENCES "Matches" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_MatchEvents_Players_PlayerId" FOREIGN KEY ("PlayerId") REFERENCES "Players" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_MatchEvents_Teams_TeamId" FOREIGN KEY ("TeamId") REFERENCES "Teams" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211002801_DecemberMatchCentreEvents') THEN
    CREATE INDEX "IX_MatchEvents_MatchId_Minute_Id" ON "MatchEvents" ("MatchId", "Minute", "Id");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211002801_DecemberMatchCentreEvents') THEN
    CREATE INDEX "IX_MatchEvents_PlayerId" ON "MatchEvents" ("PlayerId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211002801_DecemberMatchCentreEvents') THEN
    CREATE INDEX "IX_MatchEvents_TeamId" ON "MatchEvents" ("TeamId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261211002801_DecemberMatchCentreEvents') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261211002801_DecemberMatchCentreEvents', '10.0.10');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261212185103_StatsBombFullImport') THEN
    ALTER TABLE "Seasons" DROP CONSTRAINT ck_season_status;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261212185103_StatsBombFullImport') THEN
    ALTER TABLE "MatchEvents" DROP CONSTRAINT ck_match_event_minute;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261212185103_StatsBombFullImport') THEN
    DROP INDEX "IX_Matches_KickoffUtc_Id";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261212185103_StatsBombFullImport') THEN
    DROP INDEX "IX_Matches_SeasonId_KickoffUtc_Id";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261212185103_StatsBombFullImport') THEN
    ALTER TABLE "Matches" ALTER COLUMN "KickoffUtc" DROP NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261212185103_StatsBombFullImport') THEN
    ALTER TABLE "Matches" ADD "KickoffLocalDate" date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261212185103_StatsBombFullImport') THEN
    ALTER TABLE "Matches" ADD "KickoffLocalTime" time without time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261212185103_StatsBombFullImport') THEN
    ALTER TABLE "Competitions" ALTER COLUMN "IsActive" DROP NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261212185103_StatsBombFullImport') THEN
    ALTER TABLE "Matches" ADD "KickoffSortUtc" timestamp with time zone GENERATED ALWAYS AS (COALESCE("KickoffUtc", ("KickoffLocalDate" + COALESCE("KickoffLocalTime", TIME '00:00')) AT TIME ZONE 'UTC')) STORED NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261212185103_StatsBombFullImport') THEN
    CREATE TABLE "StatsBombMatchData" (
        "MatchId" uuid NOT NULL,
        "SourceVersion" text,
        "EventsJson" jsonb NOT NULL,
        "LineupJson" jsonb NOT NULL,
        CONSTRAINT "PK_StatsBombMatchData" PRIMARY KEY ("MatchId"),
        CONSTRAINT "FK_StatsBombMatchData_Matches_MatchId" FOREIGN KEY ("MatchId") REFERENCES "Matches" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261212185103_StatsBombFullImport') THEN
    ALTER TABLE "Seasons" ADD CONSTRAINT ck_season_status CHECK ("Status" IN ('upcoming', 'active', 'completed', 'unknown'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261212185103_StatsBombFullImport') THEN
    ALTER TABLE "MatchEvents" ADD CONSTRAINT ck_match_event_minute CHECK ("Minute" >= 0);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261212185103_StatsBombFullImport') THEN
    CREATE INDEX "IX_Matches_KickoffSortUtc_Id" ON "Matches" ("KickoffSortUtc", "Id");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261212185103_StatsBombFullImport') THEN
    CREATE INDEX "IX_Matches_SeasonId_KickoffSortUtc_Id" ON "Matches" ("SeasonId", "KickoffSortUtc", "Id");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261212185103_StatsBombFullImport') THEN
    ALTER TABLE "Matches" ADD CONSTRAINT ck_match_kickoff CHECK ("KickoffUtc" IS NOT NULL OR "KickoffLocalDate" IS NOT NULL);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261212185103_StatsBombFullImport') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261212185103_StatsBombFullImport', '10.0.10');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261212233044_StatsBombImportProvenance') THEN
    ALTER TABLE "StatsBombMatchData" ADD "DataVersion" text;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261212233044_StatsBombImportProvenance') THEN
    ALTER TABLE "StatsBombMatchData" ADD "RetrievedAtUtc" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261212233044_StatsBombImportProvenance') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261212233044_StatsBombImportProvenance', '10.0.10');
    END IF;
END $EF$;
COMMIT;

