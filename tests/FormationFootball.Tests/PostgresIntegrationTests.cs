using FormationFootball.Application;
using FormationFootball.Domain;
using FormationFootball.Infrastructure;
using FormationFootball.Ingestion.Worker;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using System.Net;
using System.Text.Json;

namespace FormationFootball.Tests;

public sealed class PostgresIntegrationTests
{
    private const string InitialMigration = "20261129164833_InitialFoundation";

    [Fact]
    [Trait("Category", "Integration")]
    public async Task MigrationsApplyFromEmptyAndPreviousSchemaWithoutLosingData()
    {
        await using var database = await TestSchema.CreateAsync();
        await using var db = database.CreateContext();
        var migrator = db.GetService<IMigrator>();

        await migrator.MigrateAsync(InitialMigration);
        var competitionId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"Competitions\" (\"Id\", \"Name\", \"CountryCode\") VALUES ({competitionId}, {"Existing Competition"}, {"GB"})");
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"Teams\" (\"Id\", \"Name\") VALUES ({teamId}, {"  Existing Team  "})");

        await migrator.MigrateAsync();

        var competition = await db.Competitions.SingleAsync(x => x.Id == competitionId);
        var team = await db.Teams.SingleAsync(x => x.Id == teamId);
        Assert.Equal("Existing Competition", competition.Name);
        Assert.True(competition.IsActive);
        Assert.True(competition.CreatedAtUtc > DateTimeOffset.MinValue);
        Assert.Equal("existing team", team.NormalizedName);
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task DatabaseEnforcesCanonicalConstraintsAndUpdatesAuditTimestamps()
    {
        await using var database = await TestSchema.CreateAsync();
        await using var db = database.CreateContext();
        await db.Database.MigrateAsync();

        var competition = new Competition { Id = Guid.NewGuid(), Name = "Competition", CountryCode = "GB" };
        var season = new Season
        {
            Id = Guid.NewGuid(), CompetitionId = competition.Id, Name = "2026",
            StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2026, 12, 31)
        };
        var home = new Team { Id = Guid.NewGuid(), Name = " Home " };
        var away = new Team { Id = Guid.NewGuid(), Name = "Away" };
        db.AddRange(competition, season, home, away);
        db.TeamSeasons.Add(new TeamSeason { TeamId = home.Id, SeasonId = season.Id });
        db.ExternalIdentities.Add(new ExternalIdentity
        {
            Id = Guid.NewGuid(), Source = "demo", EntityType = "team", ExternalId = "1", CanonicalId = home.Id
        });
        await db.SaveChangesAsync();

        season.Status = SeasonStatus.Upcoming;
        await db.SaveChangesAsync();
        season.Status = SeasonStatus.Completed;
        await db.SaveChangesAsync();
        var completedSeasons = await new FootballQueries(db)
            .Seasons(competition.Id, SeasonStatus.Completed, null, 20, CancellationToken.None);
        Assert.Equal(season.Id, Assert.Single(completedSeasons.Items).Id);
        var activeSeasons = await new FootballQueries(db)
            .Seasons(competition.Id, SeasonStatus.Active, null, 20, CancellationToken.None);
        Assert.Empty(activeSeasons.Items);

        Assert.Equal("home", home.NormalizedName);
        var created = home.CreatedAtUtc;
        home.Name = "New Home";
        await db.SaveChangesAsync();
        Assert.Equal(created, home.CreatedAtUtc);
        Assert.True(home.UpdatedAtUtc >= created);
        Assert.Equal("new home", home.NormalizedName);

        await AssertPostgresError(PostgresErrorCodes.UniqueViolation, () => db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"TeamSeasons\" (\"TeamId\", \"SeasonId\", \"ParticipationState\") VALUES ({home.Id}, {season.Id}, {"active"})"));
        await AssertPostgresError(PostgresErrorCodes.ForeignKeyViolation, () => db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"TeamSeasons\" (\"TeamId\", \"SeasonId\", \"ParticipationState\") VALUES ({Guid.NewGuid()}, {season.Id}, {"active"})"));
        await AssertPostgresError(PostgresErrorCodes.UniqueViolation, () => db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"ExternalIdentities\" (\"Id\", \"Source\", \"EntityType\", \"ExternalId\", \"CanonicalId\") VALUES ({Guid.NewGuid()}, {"demo"}, {"team"}, {"1"}, {away.Id})"));
        await AssertPostgresError(PostgresErrorCodes.CheckViolation, () => db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"Seasons\" (\"Id\", \"CompetitionId\", \"Name\", \"StartDate\", \"EndDate\") VALUES ({Guid.NewGuid()}, {competition.Id}, {"Invalid"}, {new DateOnly(2026, 12, 31)}, {new DateOnly(2026, 1, 1)})"));
        await AssertPostgresError(PostgresErrorCodes.CheckViolation, () => db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"Seasons\" (\"Id\", \"CompetitionId\", \"Name\", \"StartDate\", \"EndDate\", \"Status\") VALUES ({Guid.NewGuid()}, {competition.Id}, {"Invalid Status"}, {new DateOnly(2026, 1, 1)}, {new DateOnly(2026, 12, 31)}, {"cancelled"})"));
        await AssertPostgresError(PostgresErrorCodes.CheckViolation, () => db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"Matches\" (\"Id\", \"SeasonId\", \"HomeTeamId\", \"AwayTeamId\", \"KickoffUtc\", \"Status\") VALUES ({Guid.NewGuid()}, {season.Id}, {home.Id}, {home.Id}, {DateTime.UtcNow}, {"scheduled"})"));
        await AssertPostgresError(PostgresErrorCodes.CheckViolation, () => db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"Matches\" (\"Id\", \"SeasonId\", \"HomeTeamId\", \"AwayTeamId\", \"KickoffUtc\", \"Status\", \"HomeScore\", \"AwayScore\") VALUES ({Guid.NewGuid()}, {season.Id}, {home.Id}, {away.Id}, {DateTime.UtcNow}, {"finished"}, {-1}, {0})"));
        await AssertPostgresError(PostgresErrorCodes.CheckViolation, () => db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"Matches\" (\"Id\", \"SeasonId\", \"HomeTeamId\", \"AwayTeamId\", \"KickoffUtc\", \"Status\") VALUES ({Guid.NewGuid()}, {season.Id}, {home.Id}, {away.Id}, {DateTime.UtcNow}, {"unknown"})"));
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"Matches\" (\"Id\", \"SeasonId\", \"HomeTeamId\", \"AwayTeamId\", \"KickoffUtc\", \"Status\") VALUES ({Guid.NewGuid()}, {season.Id}, {home.Id}, {away.Id}, {DateTime.UtcNow}, {"postponed"})");
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO \"Matches\" (\"Id\", \"SeasonId\", \"HomeTeamId\", \"AwayTeamId\", \"KickoffUtc\", \"Status\") VALUES ({Guid.NewGuid()}, {season.Id}, {home.Id}, {away.Id}, {DateTime.UtcNow}, {"cancelled"})");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task CatalogQueriesReturnStableFilteredCursorPages()
    {
        await using var database = await TestSchema.CreateAsync();
        await using var db = database.CreateContext();
        await db.Database.MigrateAsync();

        var competitionId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var competitions = new[]
        {
            new Competition { Id = competitionId, Name = "Alpha League", CountryCode = "GB", Type = "league" },
            new Competition { Id = Guid.Parse("00000000-0000-0000-0000-000000000002"), Name = "Bravo League", CountryCode = "GB", Type = "league" },
            new Competition { Id = Guid.Parse("00000000-0000-0000-0000-000000000003"), Name = "Charlie League", CountryCode = "GB", Type = "league" },
            new Competition { Id = Guid.Parse("00000000-0000-0000-0000-000000000004"), Name = "Delta League", CountryCode = "US", Type = "league" },
            new Competition { Id = Guid.Parse("00000000-0000-0000-0000-000000000005"), Name = "Echo Cup", CountryCode = "GB", Type = "cup" },
            new Competition { Id = Guid.Parse("00000000-0000-0000-0000-000000000006"), Name = "Foxtrot League", CountryCode = "GB", Type = "league", IsActive = false }
        };
        var startDate = new DateOnly(2026, 1, 1);
        var endDate = new DateOnly(2026, 12, 31);
        var seasons = new[]
        {
            new Season { Id = Guid.Parse("00000000-0000-0000-0000-000000000101"), CompetitionId = competitionId, Name = "Active 1", StartDate = startDate, EndDate = endDate, Status = SeasonStatus.Active },
            new Season { Id = Guid.Parse("00000000-0000-0000-0000-000000000102"), CompetitionId = competitionId, Name = "Active 2", StartDate = startDate, EndDate = endDate, Status = SeasonStatus.Active },
            new Season { Id = Guid.Parse("00000000-0000-0000-0000-000000000103"), CompetitionId = competitionId, Name = "Active 3", StartDate = startDate, EndDate = endDate, Status = SeasonStatus.Active },
            new Season { Id = Guid.Parse("00000000-0000-0000-0000-000000000104"), CompetitionId = competitionId, Name = "Completed", StartDate = startDate, EndDate = endDate, Status = SeasonStatus.Completed }
        };
        db.AddRange(competitions);
        db.AddRange(seasons);
        await db.SaveChangesAsync();

        var queries = new FootballQueries(db);
        var competitionDetail = await queries.Competition(competitionId, CancellationToken.None);
        Assert.NotNull(competitionDetail);
        Assert.Equal("Alpha League", competitionDetail.Name);
        Assert.Equal("GB", competitionDetail.CountryCode);
        Assert.Equal("league", competitionDetail.Type);
        Assert.True(competitionDetail.IsActive);
        Assert.Null(await queries.Competition(Guid.NewGuid(), CancellationToken.None));

        var firstCompetitions = await queries.Competitions(null, null, null, null, 2, CancellationToken.None);
        Assert.Equal(new[] { "Alpha League", "Bravo League" }, firstCompetitions.Items.Select(x => x.Name));
        Assert.NotNull(firstCompetitions.NextCursor);
        var secondCompetitions = await queries.Competitions(
            null, null, null, firstCompetitions.NextCursor, 2, CancellationToken.None);
        Assert.Equal(new[] { "Charlie League", "Delta League" }, secondCompetitions.Items.Select(x => x.Name));
        Assert.NotNull(secondCompetitions.NextCursor);
        var lastCompetitions = await queries.Competitions(
            null, null, null, secondCompetitions.NextCursor, 2, CancellationToken.None);
        Assert.Equal(new[] { "Echo Cup", "Foxtrot League" }, lastCompetitions.Items.Select(x => x.Name));
        Assert.Null(lastCompetitions.NextCursor);

        var firstFilteredCompetitions = await queries.Competitions(
            "GB", "league", true, null, 2, CancellationToken.None);
        Assert.Equal(new[] { "Alpha League", "Bravo League" }, firstFilteredCompetitions.Items.Select(x => x.Name));
        Assert.All(firstFilteredCompetitions.Items, item =>
        {
            Assert.Equal("GB", item.CountryCode);
            Assert.Equal("league", item.Type);
            Assert.True(item.IsActive);
        });
        Assert.NotNull(firstFilteredCompetitions.NextCursor);
        var lastFilteredCompetitions = await queries.Competitions(
            "GB", "league", true, firstFilteredCompetitions.NextCursor, 2, CancellationToken.None);
        Assert.Equal("Charlie League", Assert.Single(lastFilteredCompetitions.Items).Name);
        Assert.Null(lastFilteredCompetitions.NextCursor);

        var firstSeasons = await queries.Seasons(
            competitionId, SeasonStatus.Active, null, 2, CancellationToken.None);
        Assert.Equal(seasons[..2].Select(x => x.Id), firstSeasons.Items.Select(x => x.Id));
        Assert.NotNull(firstSeasons.NextCursor);
        var lastSeasons = await queries.Seasons(
            competitionId, SeasonStatus.Active, firstSeasons.NextCursor, 2, CancellationToken.None);
        Assert.Equal(seasons[2].Id, Assert.Single(lastSeasons.Items).Id);
        Assert.Null(lastSeasons.NextCursor);
        var completed = await queries.Seasons(
            competitionId, SeasonStatus.Completed, null, 2, CancellationToken.None);
        Assert.Equal(seasons[3].Id, Assert.Single(completed.Items).Id);
        Assert.Null(completed.NextCursor);

        Assert.Throws<ArgumentException>(() => CatalogCursor.DecodeSeason(firstCompetitions.NextCursor!));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TeamQueriesFilterBySeasonCompetitionCountryAndNameAcrossCursorPages()
    {
        await using var database = await TestSchema.CreateAsync();
        await using var db = database.CreateContext();
        await db.Database.MigrateAsync();

        var competition = new Competition { Id = Guid.NewGuid(), Name = "GB League", CountryCode = "GB" };
        var otherCompetition = new Competition { Id = Guid.NewGuid(), Name = "US League", CountryCode = "US" };
        var season = new Season
        {
            Id = Guid.NewGuid(), CompetitionId = competition.Id, Name = "2026",
            StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2026, 12, 31)
        };
        var otherSeason = new Season
        {
            Id = Guid.NewGuid(), CompetitionId = otherCompetition.Id, Name = "2026",
            StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2026, 12, 31)
        };
        var alpha = new Team { Id = Guid.NewGuid(), Name = "Alpha FC", CountryCode = "GB", ShortName = "Alpha" };
        var bravo = new Team { Id = Guid.NewGuid(), Name = "Bravo FC", CountryCode = "GB" };
        var charlie = new Team { Id = Guid.NewGuid(), Name = "Charlie FC", CountryCode = "GB" };
        var delta = new Team { Id = Guid.NewGuid(), Name = "Delta FC", CountryCode = "US" };
        db.AddRange(competition, otherCompetition, season, otherSeason, alpha, bravo, charlie, delta);
        db.TeamSeasons.AddRange(
            new TeamSeason { TeamId = alpha.Id, SeasonId = season.Id },
            new TeamSeason { TeamId = bravo.Id, SeasonId = season.Id },
            new TeamSeason { TeamId = charlie.Id, SeasonId = otherSeason.Id },
            new TeamSeason { TeamId = delta.Id, SeasonId = otherSeason.Id });
        await db.SaveChangesAsync();

        var queries = new FootballQueries(db);
        var firstPage = await queries.Teams(null, competition.Id, "GB", " fc ", null, 1, CancellationToken.None);
        Assert.Equal(alpha.Id, Assert.Single(firstPage.Items).Id);
        Assert.Equal("Alpha", firstPage.Items[0].ShortName);
        Assert.NotNull(firstPage.NextCursor);

        var secondPage = await queries.Teams(
            null, competition.Id, "GB", "fc", firstPage.NextCursor, 1, CancellationToken.None);
        Assert.Equal(bravo.Id, Assert.Single(secondPage.Items).Id);
        Assert.Null(secondPage.NextCursor);

        var seasonTeams = await queries.Teams(season.Id, null, null, null, null, 10, CancellationToken.None);
        Assert.Equal(new[] { alpha.Id, bravo.Id }, seasonTeams.Items.Select(x => x.Id));
        var countryTeams = await queries.Teams(null, null, "US", null, null, 10, CancellationToken.None);
        Assert.Equal(delta.Id, Assert.Single(countryTeams.Items).Id);
        var otherCompetitionTeams = await queries.Teams(null, otherCompetition.Id, null, null, null, 10, CancellationToken.None);
        Assert.Equal(new[] { charlie.Id, delta.Id }, otherCompetitionTeams.Items.Select(x => x.Id));

        var teamDetail = await queries.Team(alpha.Id, CancellationToken.None);
        Assert.NotNull(teamDetail);
        Assert.Equal("Alpha FC", teamDetail.Name);
        Assert.Equal("Alpha", teamDetail.ShortName);
        Assert.Equal("GB", teamDetail.CountryCode);
        Assert.Null(await queries.Team(Guid.NewGuid(), CancellationToken.None));

        Assert.Throws<ArgumentException>(() => CatalogCursor.DecodeCompetition(firstPage.NextCursor!));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task CatalogCursorQueryPlansUseCompositeIndexes()
    {
        await using var database = await TestSchema.CreateAsync();
        await using var db = database.CreateContext();
        await db.Database.MigrateAsync();

        var plans = new Dictionary<string, string[]>
        {
            ["competitions"] = await ExplainAsync(
                db,
                """
                SELECT "Id", "Name"
                FROM "Competitions"
                WHERE "CountryCode" = 'GB' AND "Type" = 'league' AND "IsActive" = true
                ORDER BY "Name", "Id"
                LIMIT 21
                """,
                "IX_Competitions_CountryCode_Type_IsActive"),
            ["seasons"] = await ExplainAsync(
                db,
                """
                SELECT "Id", "StartDate"
                FROM "Seasons"
                WHERE "CompetitionId" = '00000000-0000-0000-0000-000000000001'
                  AND "Status" = 'active'
                ORDER BY "StartDate" DESC, "Id"
                LIMIT 21
                """,
                "IX_Seasons_CompetitionId_Status_StartDate_Id"),
            ["teams"] = await ExplainAsync(
                db,
                """
                SELECT "Id", "Name"
                FROM "Teams"
                WHERE "CountryCode" = 'GB'
                ORDER BY "Name", "Id"
                LIMIT 21
                """,
                "IX_Teams_CountryCode_Name_Id"),
            ["players"] = await ExplainAsync(
                db,
                """
                SELECT "Id", "DisplayName"
                FROM "Players"
                WHERE "NormalizedDisplayName" LIKE '%example%'
                ORDER BY "DisplayName", "Id"
                LIMIT 21
                """,
                "IX_Players_DisplayName_Id"),
            ["matches"] = await ExplainAsync(
                db,
                """
                SELECT "Id", "KickoffSortUtc"
                FROM "Matches"
                WHERE "SeasonId" = '00000000-0000-0000-0000-000000000001'
                ORDER BY "KickoffSortUtc", "Id"
                LIMIT 21
                """,
                "IX_Matches_SeasonId_KickoffSortUtc_Id")
        };

        Assert.Equal(5, plans.Count);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task PlayerQueriesSearchCaseInsensitivelyAndPageAcrossTiedNames()
    {
        await using var database = await TestSchema.CreateAsync();
        await using var db = database.CreateContext();
        await db.Database.MigrateAsync();

        var firstId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var secondId = Guid.Parse("00000000-0000-0000-0000-000000000002");
        var thirdId = Guid.Parse("00000000-0000-0000-0000-000000000003");
        db.Players.AddRange(
            new Player
            {
                Id = firstId, DisplayName = "Alex Example", FirstName = "Alex", LastName = "Example",
                BirthDate = new DateOnly(2000, 1, 2), NationalityCode = "GB"
            },
            new Player { Id = secondId, DisplayName = "Alex Example", FirstName = "Alex", LastName = "Example" },
            new Player { Id = thirdId, DisplayName = "Beth Example", FirstName = "Beth", LastName = "Example" });
        await db.SaveChangesAsync();

        var queries = new FootballQueries(db);
        var firstPage = await queries.Players(" EXAMPLE ", null, 1, CancellationToken.None);
        Assert.Equal(firstId, Assert.Single(firstPage.Items).Id);
        Assert.Equal(new DateOnly(2000, 1, 2), firstPage.Items[0].BirthDate);
        Assert.NotNull(firstPage.NextCursor);

        var secondPage = await queries.Players("example", firstPage.NextCursor, 1, CancellationToken.None);
        Assert.Equal(secondId, Assert.Single(secondPage.Items).Id);
        Assert.NotNull(secondPage.NextCursor);

        var lastPage = await queries.Players("example", secondPage.NextCursor, 1, CancellationToken.None);
        Assert.Equal(thirdId, Assert.Single(lastPage.Items).Id);
        Assert.Null(lastPage.NextCursor);

        var emptySearch = await queries.Players("not-a-player", null, 10, CancellationToken.None);
        Assert.Empty(emptySearch.Items);
        var playerDetail = await queries.Player(firstId, CancellationToken.None);
        Assert.NotNull(playerDetail);
        Assert.Equal("Alex Example", playerDetail.DisplayName);
        Assert.Equal("Alex", playerDetail.FirstName);
        Assert.Equal("Example", playerDetail.LastName);
        Assert.Equal(new DateOnly(2000, 1, 2), playerDetail.BirthDate);
        Assert.Equal("GB", playerDetail.NationalityCode);
        Assert.Null(await queries.Player(Guid.NewGuid(), CancellationToken.None));
        Assert.Throws<ArgumentException>(() => CatalogCursor.DecodeTeam(firstPage.NextCursor!));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task MatchQueryReturnsDetailsAndNullForMissingMatches()
    {
        await using var database = await TestSchema.CreateAsync();
        await using var db = database.CreateContext();
        await db.Database.MigrateAsync();

        var competition = new Competition { Id = Guid.NewGuid(), Name = "Competition", CountryCode = "GB" };
        var season = new Season
        {
            Id = Guid.NewGuid(), CompetitionId = competition.Id, Name = "2026",
            StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2026, 12, 31)
        };
        var home = new Team { Id = Guid.NewGuid(), Name = "Home", CountryCode = "GB" };
        var away = new Team { Id = Guid.NewGuid(), Name = "Away" };
        var other = new Team { Id = Guid.NewGuid(), Name = "Other" };
        var kickoff = new DateTime(2026, 12, 1, 19, 0, 0, DateTimeKind.Utc);
        var match = new Match
        {
            Id = Guid.NewGuid(), SeasonId = season.Id, HomeTeamId = home.Id, AwayTeamId = away.Id,
            HomeTeam = home, AwayTeam = away, KickoffUtc = kickoff, Status = MatchStatus.Finished,
            HomeScore = 2, AwayScore = 1, Round = "Final"
        };
        var upcomingMatch = new Match
        {
            Id = Guid.NewGuid(), SeasonId = season.Id, HomeTeamId = away.Id, AwayTeamId = other.Id,
            HomeTeam = away, AwayTeam = other, KickoffUtc = kickoff.AddDays(1), Status = MatchStatus.Scheduled
        };
        db.AddRange(competition, season, home, away, other, match, upcomingMatch);
        db.TeamSeasons.AddRange(
            new TeamSeason { TeamId = home.Id, SeasonId = season.Id },
            new TeamSeason { TeamId = away.Id, SeasonId = season.Id },
            new TeamSeason { TeamId = other.Id, SeasonId = season.Id });
        await db.SaveChangesAsync();

        var queries = new FootballQueries(db);
        var overview = await queries.SeasonOverview(season.Id, CancellationToken.None);
        Assert.NotNull(overview);
        Assert.Equal(competition.Id, overview.Competition.Id);
        Assert.Equal(match.Id, Assert.Single(overview.Stages.Single(x => x.Name == "Final").Matches).Id);
        Assert.Equal(upcomingMatch.Id, Assert.Single(overview.Stages.Single(x => x.Name == "Stage unavailable").Matches).Id);
        Assert.Null(await queries.SeasonOverview(Guid.NewGuid(), CancellationToken.None));
        var history = await queries.TeamHistory(home.Id, CancellationToken.None);
        Assert.NotNull(history);
        Assert.Equal(season.Id, Assert.Single(history.Seasons).SeasonId);
        Assert.Equal(match.Id, Assert.Single(history.RecentMatches).Id);
        Assert.Null(await queries.TeamHistory(Guid.NewGuid(), CancellationToken.None));
        var result = await queries.Match(match.Id, CancellationToken.None);
        Assert.NotNull(result);
        Assert.Equal(match.Id, result.Id);
        Assert.Equal(season.Id, result.SeasonId);
        Assert.Equal(kickoff, result.KickoffUtc);
        Assert.Equal(MatchStatus.Finished, result.Status);
        Assert.Equal(new TeamDto(home.Id, home.Name, "GB"), result.Home);
        Assert.Equal(new TeamDto(away.Id, away.Name, null), result.Away);
        Assert.Equal(new ScoreDto(2, 1), result.Score);
        Assert.Null(await queries.Match(Guid.NewGuid(), CancellationToken.None));

        var finishedForHome = await queries.Matches(
            season.Id, home.Id, MatchStatus.Finished, null, null, null, 20, CancellationToken.None);
        var listedMatch = Assert.Single(finishedForHome.Items);
        Assert.Equal(match.Id, listedMatch.Id);
        Assert.Equal("GB", listedMatch.Home.CountryCode);
        var matchDetail = await queries.MatchDetail(match.Id, CancellationToken.None);
        Assert.NotNull(matchDetail);
        Assert.Equal("GB", matchDetail.Home.CountryCode);
        var scheduledForOther = await queries.Matches(
            season.Id, other.Id, MatchStatus.Scheduled, null, null, null, 20, CancellationToken.None);
        Assert.Equal(upcomingMatch.Id, Assert.Single(scheduledForOther.Items).Id);
        var noScheduledHomeMatches = await queries.Matches(
            season.Id, home.Id, MatchStatus.Scheduled, null, null, null, 20, CancellationToken.None);
        Assert.Empty(noScheduledHomeMatches.Items);

        var firstTimeRange = await queries.Matches(
            season.Id, null, null, kickoff, kickoff.AddDays(1), null, 20, CancellationToken.None);
        Assert.Equal(match.Id, Assert.Single(firstTimeRange.Items).Id);
        var secondTimeRange = await queries.Matches(
            season.Id, null, null, kickoff.AddDays(1), kickoff.AddDays(2), null, 20, CancellationToken.None);
        Assert.Equal(upcomingMatch.Id, Assert.Single(secondTimeRange.Items).Id);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ApplicationEnforcesCanonicalAndParticipationReferences()
    {
        await using var database = await TestSchema.CreateAsync();
        await using var db = database.CreateContext();
        await db.Database.MigrateAsync();

        var competition = new Competition { Id = Guid.NewGuid(), Name = "Competition", CountryCode = "GB" };
        var season = new Season
        {
            Id = Guid.NewGuid(), CompetitionId = competition.Id, Name = "2026",
            StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2026, 12, 31)
        };
        var home = new Team { Id = Guid.NewGuid(), Name = "Home" };
        var away = new Team { Id = Guid.NewGuid(), Name = "Away" };
        db.AddRange(competition, season, home, away);
        db.TeamSeasons.Add(new TeamSeason { TeamId = home.Id, SeasonId = season.Id });
        await db.SaveChangesAsync();

        var invalidEntityType = new ExternalIdentity
        {
            Id = Guid.NewGuid(), Source = "source", EntityType = "coach",
            ExternalId = "coach-1", CanonicalId = Guid.NewGuid()
        };
        db.ExternalIdentities.Add(invalidEntityType);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.Entry(invalidEntityType).State = EntityState.Detached;

        var invalidSeasonStatus = new Season
        {
            Id = Guid.NewGuid(), CompetitionId = competition.Id, Name = "Invalid Status",
            StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2026, 12, 31),
            Status = "cancelled"
        };
        db.Seasons.Add(invalidSeasonStatus);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.Entry(invalidSeasonStatus).State = EntityState.Detached;

        var wrongTargetType = new ExternalIdentity
        {
            Id = Guid.NewGuid(), Source = "source", EntityType = "team",
            ExternalId = "team-1", CanonicalId = season.Id
        };
        db.ExternalIdentities.Add(wrongTargetType);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.Entry(wrongTargetType).State = EntityState.Detached;

        var missingParticipation = new Match
        {
            Id = Guid.NewGuid(), SeasonId = season.Id, HomeTeamId = home.Id, AwayTeamId = away.Id,
            HomeTeam = home, AwayTeam = away, KickoffUtc = DateTime.UtcNow, Status = "scheduled"
        };
        db.Matches.Add(missingParticipation);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.Entry(missingParticipation).State = EntityState.Detached;

        var invalidMatchStatus = new Match
        {
            Id = Guid.NewGuid(), SeasonId = season.Id, HomeTeamId = home.Id, AwayTeamId = away.Id,
            HomeTeam = home, AwayTeam = away, KickoffUtc = DateTime.UtcNow, Status = "unknown"
        };
        db.Matches.Add(invalidMatchStatus);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.Entry(invalidMatchStatus).State = EntityState.Detached;

        db.TeamSeasons.Add(new TeamSeason { TeamId = away.Id, SeasonId = season.Id });
        db.ExternalIdentities.Add(new ExternalIdentity
        {
            Id = Guid.NewGuid(), Source = "source", EntityType = "team",
            ExternalId = "team-1", CanonicalId = away.Id
        });
        db.Matches.Add(missingParticipation);
        await db.SaveChangesAsync();

        var awayParticipation = await db.TeamSeasons.SingleAsync(row =>
            row.TeamId == away.Id && row.SeasonId == season.Id);
        db.TeamSeasons.Remove(awayParticipation);
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        db.Entry(awayParticipation).State = EntityState.Unchanged;

        var player = new Player { Id = Guid.NewGuid(), DisplayName = "Player" };
        var playerIdentity = new ExternalIdentity
        {
            Id = Guid.NewGuid(), Source = "source", EntityType = "player",
            ExternalId = "player-1", CanonicalId = player.Id
        };
        db.AddRange(player, playerIdentity);
        await db.SaveChangesAsync();
        db.Players.Remove(player);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.Entry(player).State = EntityState.Unchanged;
        db.ExternalIdentities.Remove(playerIdentity);
        db.Players.Remove(player);
        await db.SaveChangesAsync();

        var synchronousMissingTarget = new ExternalIdentity
        {
            Id = Guid.NewGuid(), Source = "source", EntityType = "player",
            ExternalId = "player-1", CanonicalId = Guid.NewGuid()
        };
        db.ExternalIdentities.Add(synchronousMissingTarget);
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task StatsBombImportResumesAndKeepsSeasonsWithSharedSourceIdsSeparate()
    {
        await using var database = await TestSchema.CreateAsync();
        await using var db = database.CreateContext();
        await db.Database.MigrateAsync();
        var handler = new StatsBombTestHandler { FailSecondMatch = true };
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") };
        var importer = new StatsBombOpenDataImporter(db, http);

        await Assert.ThrowsAsync<HttpRequestException>(() => importer.ImportAllAsync(false, null, CancellationToken.None));
        Assert.Equal(2, await db.Competitions.CountAsync());
        Assert.Equal(2, await db.Seasons.CountAsync());
        Assert.Equal(2, await db.Matches.CountAsync());
        Assert.Equal("ZZ", (await db.Competitions.SingleAsync(x => x.Name == "League")).CountryCode);
        Assert.Equal(1, await db.StatsBombMatchData.CountAsync());
        Assert.Equal(1, await db.MatchEvents.CountAsync());
        var firstImport = await db.StatsBombMatchData.AsNoTracking().SingleAsync();
        Assert.Equal("1.1.0", firstImport.DataVersion);
        Assert.InRange(firstImport.RetrievedAtUtc!.Value, DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow);

        handler.FailSecondMatch = false;
        var result = await importer.ImportAllAsync(false, null, CancellationToken.None);
        Assert.Equal(1, result.ImportedMatchData);
        Assert.Equal(1, result.SkippedMatchData);
        Assert.Equal(1, handler.FirstEventRequests);
        Assert.Equal(2, await db.StatsBombMatchData.CountAsync());
        Assert.Contains(await db.StatsBombMatchData.AsNoTracking().ToListAsync(), x => x.DataVersion is null && x.RetrievedAtUtc != null);
        Assert.Equal(2, await db.MatchEvents.CountAsync());
        Assert.Equal(2, await db.Seasons.Select(x => x.Id).Distinct().CountAsync());
        Assert.Contains(await db.Matches.ToListAsync(), x => x.KickoffUtc == null && x.KickoffLocalTime == null);
        Assert.Equal("FR", (await db.Players.SingleAsync(x => x.DisplayName == "Player One")).NationalityCode);
        Assert.Contains("\"Pass\"", (await db.StatsBombMatchData.FirstAsync()).EventsJson);
        var queries = new FootballQueries(db);
        var importedPlayer = await db.Players.SingleAsync(x => x.DisplayName == "Player One");
        var highlights = await queries.PlayerHighlights(importedPlayer.Id, CancellationToken.None);
        Assert.NotNull(highlights);
        Assert.Equal(1, highlights.Goals);
        Assert.Equal(0, highlights.YellowCards);
        Assert.Equal(1, highlights.MatchesWithHighlights);
        Assert.Null(await queries.PlayerHighlights(Guid.NewGuid(), CancellationToken.None));
        var page = await queries.Matches(null, null, null, null, null, null, 1, CancellationToken.None);
        Assert.NotNull(page.NextCursor);
        var nextPage = await queries.Matches(null, null, null, null, null, page.NextCursor, 1, CancellationToken.None);
        Assert.NotEqual(page.Items[0].Id, nextPage.Items[0].Id);
        Assert.True((await queries.MatchDetail(page.Items[0].Id, CancellationToken.None))!.EventsAvailable);
        Assert.Contains("\"Pass\"", (await queries.StatsBombEvents(page.Items[0].Id, CancellationToken.None))!);
        var filtered = await queries.Matches(null, null, null, DateTime.UnixEpoch, null, null, 20, CancellationToken.None);
        Assert.Empty(filtered.Items);

        await importer.ImportAllAsync(true, null, CancellationToken.None);
        Assert.Equal(2, await db.StatsBombMatchData.CountAsync());
        Assert.Equal(2, await db.MatchEvents.CountAsync());
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task RejectedMatchDataPreservesCommittedImportsAndCanResume()
    {
        await using var database = await TestSchema.CreateAsync();
        await using var db = database.CreateContext();
        await db.Database.MigrateAsync();
        var handler = new StatsBombTestHandler { RejectSecondMatch = true };
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") };
        var importer = new StatsBombOpenDataImporter(db, http);

        var rejection = await Assert.ThrowsAsync<ImportDataRejectedException>(() =>
            importer.ImportAllAsync(false, null, CancellationToken.None));

        Assert.Equal("match-data", rejection.Stage);
        Assert.Equal("102", rejection.RecordId);
        Assert.Contains("data/events/102.json", rejection.SourceFiles);
        Assert.Equal(2, await db.Matches.CountAsync());
        Assert.Equal(1, await db.StatsBombMatchData.CountAsync());
        Assert.Equal(1, await db.MatchEvents.CountAsync());
        Assert.False(await db.Players.AnyAsync(x => x.DisplayName == "Player Two"));

        handler.RejectSecondMatch = false;
        var resumed = await importer.ImportAllAsync(false, null, CancellationToken.None);
        Assert.Equal(1, resumed.ImportedMatchData);
        Assert.Equal(1, resumed.SkippedMatchData);
        Assert.Equal(1, handler.FirstEventRequests);
        Assert.Equal(2, await db.StatsBombMatchData.CountAsync());
        Assert.Equal(2, await db.MatchEvents.CountAsync());
        Assert.Equal(2, await db.Players.CountAsync());

        var storedData = await db.StatsBombMatchData.AsNoTracking()
            .OrderBy(x => x.MatchId).Select(x => new { x.MatchId, x.SourceVersion, x.EventsJson }).ToListAsync();
        handler.RejectSecondMatch = true;
        await Assert.ThrowsAsync<ImportDataRejectedException>(() =>
            importer.ImportAllAsync(true, null, CancellationToken.None));

        var afterRejectedRefresh = await db.StatsBombMatchData.AsNoTracking()
            .OrderBy(x => x.MatchId).Select(x => new { x.MatchId, x.SourceVersion, x.EventsJson }).ToListAsync();
        Assert.Equal(storedData, afterRejectedRefresh);
        Assert.Equal(2, await db.MatchEvents.CountAsync());
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("""[{"id":"00000000-0000-0000-0000-000000000101","period":1,"minute":15,"type":{"name":"Shot"},"shot":{"outcome":{"name":"Goal"}}}]""")]
    [InlineData("""[{"id":"00000000-0000-0000-0000-000000000101","period":1,"minute":15,"type":{"name":"Shot"},"shot":{"outcome":{"name":"Goal"}},"team":{"id":1}},{"id":"00000000-0000-0000-0000-000000000101","period":1,"minute":20,"type":{"name":"Own Goal For"},"team":{"id":2}}]""")]
    public async Task InvalidHighlightsCannotReplacePreviouslyImportedMatchData(string invalidEvents)
    {
        await using var database = await TestSchema.CreateAsync();
        await using var db = database.CreateContext();
        await db.Database.MigrateAsync();
        var handler = new StatsBombTestHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") };
        var importer = new StatsBombOpenDataImporter(db, http);
        await importer.ImportAllAsync(false, null, CancellationToken.None);
        var before = await db.StatsBombMatchData.AsNoTracking().OrderBy(x => x.MatchId)
            .Select(x => new { x.MatchId, x.SourceVersion, x.EventsJson, x.LineupJson, x.RetrievedAtUtc }).ToListAsync();
        var eventsBefore = await db.MatchEvents.AsNoTracking().OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.MatchId, x.TeamId, x.Type, x.Minute }).ToListAsync();

        handler.FirstEventsOverride = invalidEvents;
        var rejection = await Assert.ThrowsAsync<ImportDataRejectedException>(() =>
            importer.ImportAllAsync(true, null, CancellationToken.None));

        Assert.Equal("match-data", rejection.Stage);
        Assert.Equal("101", rejection.RecordId);
        Assert.Equal(before, await db.StatsBombMatchData.AsNoTracking().OrderBy(x => x.MatchId)
            .Select(x => new { x.MatchId, x.SourceVersion, x.EventsJson, x.LineupJson, x.RetrievedAtUtc }).ToListAsync());
        Assert.Equal(eventsBefore, await db.MatchEvents.AsNoTracking().OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.MatchId, x.TeamId, x.Type, x.Minute }).ToListAsync());

        handler.FirstEventsOverride = null;
        var resumed = await importer.ImportAllAsync(true, 1, CancellationToken.None);
        Assert.Equal(1, resumed.ImportedMatchData);
    }

    private sealed class StatsBombTestHandler : HttpMessageHandler
    {
        public bool FailSecondMatch { get; set; }
        public bool RejectSecondMatch { get; set; }
        public string? FirstEventsOverride { get; set; }
        public int FirstEventRequests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/data/events/101.json") FirstEventRequests++;
            if (path == "/data/events/102.json" && FailSecondMatch)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            var json = path switch
            {
                "/data/competitions.json" => """
                    [{"competition_id":43,"season_id":3,"competition_name":"Cup","country_name":"International","season_name":"2018","competition_international":true},
                     {"competition_id":55,"season_id":3,"competition_name":"League","country_name":"Europe","season_name":"2018","competition_international":false}]
                    """,
                "/data/matches/43/3.json" => MatchJson(101, "18:00:00", 1, 2),
                "/data/matches/55/3.json" => MatchJson(102, null, 3, 4),
                "/data/lineups/101.json" => """[{"lineup":[{"player_id":10,"player_name":"Player One","country":{"name":"France"}}]}]""",
                "/data/lineups/102.json" => """[{"lineup":[{"player_id":11,"player_name":"Player Two","country":{"name":"France"}}]}]""",
                "/data/events/101.json" => FirstEventsOverride ?? EventsJson(1, 10, "Player One", "00000000-0000-0000-0000-000000000101"),
                "/data/events/102.json" => RejectSecondMatch
                    ? "{ invalid json"
                    : EventsJson(3, 11, "Player Two", "00000000-0000-0000-0000-000000000102"),
                _ => throw new InvalidOperationException($"Unexpected request: {path}")
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
        }

        private static string MatchJson(int id, string? time, int home, int away) => JsonSerializer.Serialize(new[]
        {
            new
            {
                match_id = id, match_date = "2018-06-14", kick_off = time, last_updated = "v1",
                metadata = id == 101 ? new { data_version = "1.1.0" } : null,
                home_score = 1, away_score = 0,
                home_team = new { home_team_id = home, home_team_name = $"Home {home}" },
                away_team = new { away_team_id = away, away_team_name = $"Away {away}" }
            }
        });

        private static string EventsJson(int team, int player, string name, string id) => JsonSerializer.Serialize(new object[]
        {
            new { id, period = 1, minute = 131, type = new { name = "Shot" }, shot = new { outcome = new { name = "Goal" } },
                team = new { id = team }, player = new { id = player, name } },
            new { id = "00000000-0000-0000-0000-000000000099", period = 1, minute = 1, type = new { name = "Pass" } }
        });
    }

    private static async Task AssertPostgresError(string sqlState, Func<Task<int>> operation)
    {
        var exception = await Assert.ThrowsAsync<PostgresException>(operation);
        Assert.Equal(sqlState, exception.SqlState);
    }

    private static async Task<string[]> ExplainAsync(FootballDbContext db, string sql, string expectedIndex)
    {
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        await connection.OpenAsync();
        try
        {
            await using (var setting = new NpgsqlCommand("SET enable_seqscan = off", connection))
                await setting.ExecuteNonQueryAsync();
            await using var command = new NpgsqlCommand($"EXPLAIN {sql}", connection);
            await using var reader = await command.ExecuteReaderAsync();
            var lines = new List<string>();
            while (await reader.ReadAsync())
                lines.Add(reader.GetString(0));
            Assert.Contains(lines, line => line.Contains(expectedIndex, StringComparison.Ordinal));
            return lines.ToArray();
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    private sealed class TestSchema : IAsyncDisposable
    {
        private readonly NpgsqlConnection connection;
        private readonly string schemaName;
        private readonly string connectionString;

        private TestSchema(NpgsqlConnection connection, string schemaName, string connectionString)
        {
            this.connection = connection;
            this.schemaName = schemaName;
            this.connectionString = connectionString;
        }

        public static async Task<TestSchema> CreateAsync()
        {
            var value = Environment.GetEnvironmentVariable("ConnectionStrings__Football");
            if (string.IsNullOrWhiteSpace(value))
                throw new InvalidOperationException("Set ConnectionStrings__Football to a disposable PostgreSQL test database.");

            var builder = new NpgsqlConnectionStringBuilder(value);
            if (!string.Equals(builder.Database, "formationfootball_test", StringComparison.Ordinal))
                throw new InvalidOperationException("Integration tests require a database named formationfootball_test.");

            var connection = new NpgsqlConnection(builder.ConnectionString);
            try
            {
                await connection.OpenAsync();
                var name = $"football_test_{Guid.NewGuid():N}";
                await using var command = new NpgsqlCommand($"CREATE SCHEMA \"{name}\"", connection);
                await command.ExecuteNonQueryAsync();
                builder.SearchPath = name;
                return new TestSchema(connection, name, builder.ConnectionString);
            }
            catch
            {
                await connection.DisposeAsync();
                throw;
            }
        }

        public FootballDbContext CreateContext() =>
            new(new DbContextOptionsBuilder<FootballDbContext>().UseNpgsql(connectionString).Options);

        public async ValueTask DisposeAsync()
        {
            try
            {
                await using var command = new NpgsqlCommand($"DROP SCHEMA \"{schemaName}\" CASCADE", connection);
                await command.ExecuteNonQueryAsync();
            }
            finally
            {
                await connection.DisposeAsync();
            }
        }
    }
}
