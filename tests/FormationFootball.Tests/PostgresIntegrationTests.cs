using FormationFootball.Domain;
using FormationFootball.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using System.Diagnostics;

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
            .Seasons(competition.Id, SeasonStatus.Completed, CancellationToken.None);
        Assert.Equal(season.Id, Assert.Single(completedSeasons).Id);
        Assert.Empty(await new FootballQueries(db)
            .Seasons(competition.Id, SeasonStatus.Active, CancellationToken.None));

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
    public async Task DemoLoaderCanBeReplayedWithoutDuplicates()
    {
        await using var database = await TestSchema.CreateAsync();
        await using var db = database.CreateContext();
        await db.Database.MigrateAsync();
        await database.RunDemoLoaderAsync();
        await database.RunDemoLoaderAsync();

        Assert.Equal(1, await db.Competitions.CountAsync());
        Assert.Equal(1, await db.Seasons.CountAsync());
        Assert.Equal(2, await db.Teams.CountAsync());
        Assert.Equal(1, await db.Players.CountAsync());
        Assert.Equal(2, await db.TeamSeasons.CountAsync());
        Assert.Equal(1, await db.Matches.CountAsync());
        Assert.Equal(6, await db.ExternalIdentities.CountAsync());
    }

    private static async Task AssertPostgresError(string sqlState, Func<Task<int>> operation)
    {
        var exception = await Assert.ThrowsAsync<PostgresException>(operation);
        Assert.Equal(sqlState, exception.SqlState);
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

        public async Task RunDemoLoaderAsync()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "FormationFootballPlatform.sln")))
                directory = directory.Parent;
            if (directory is null)
                throw new InvalidOperationException("Could not locate the solution to run the demo loader.");

            var start = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = directory.FullName,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            start.ArgumentList.Add("run");
            start.ArgumentList.Add("--project");
            start.ArgumentList.Add(Path.Combine(directory.FullName, "src", "FormationFootball.Ingestion.Worker"));
            start.ArgumentList.Add("--no-restore");
            start.Environment["ConnectionStrings__Football"] = connectionString;
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start the demo loader.");
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            Assert.True(process.ExitCode == 0, $"Demo loader failed. {await output}\n{await errors}");
        }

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
