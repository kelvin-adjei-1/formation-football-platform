using System.Net;
using System.Text.Json;
using FormationFootball.Infrastructure;
using FormationFootball.Ingestion.Worker;
using Microsoft.EntityFrameworkCore;

namespace FormationFootball.Tests;

public sealed class ImporterDryRunTests
{
    [Fact]
    public async Task ValidatesAtMostTheConfiguredMatchCountWithoutDatabaseAccess()
    {
        var handler = new DryRunHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") };
        var options = new DbContextOptionsBuilder<FootballDbContext>().Options;
        await using var db = new FootballDbContext(options);
        var importer = new StatsBombOpenDataImporter(db, http);

        var result = await importer.ImportAllAsync(false, 1, CancellationToken.None, dryRun: true);

        Assert.Equal(1, result.SeasonCount);
        Assert.Equal(2, result.MatchCount);
        Assert.Equal(1, result.ValidatedMatchData);
        Assert.Equal(0, result.ImportedMatchData);
        Assert.Equal(0, result.SkippedMatchData);
        Assert.Contains("/data/lineups/101.json", handler.RequestedPaths);
        Assert.Contains("/data/events/101.json", handler.RequestedPaths);
        Assert.DoesNotContain("/data/lineups/102.json", handler.RequestedPaths);
        Assert.DoesNotContain("/data/events/102.json", handler.RequestedPaths);
    }

    [Fact]
    public async Task ZeroMatchLimitValidatesCatalogueWithoutDownloadingEventFiles()
    {
        var handler = new DryRunHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") };
        var options = new DbContextOptionsBuilder<FootballDbContext>().Options;
        await using var db = new FootballDbContext(options);
        var importer = new StatsBombOpenDataImporter(db, http);

        var result = await importer.ImportAllAsync(false, 0, CancellationToken.None, dryRun: true);

        Assert.Equal(1, result.SeasonCount);
        Assert.Equal(2, result.MatchCount);
        Assert.Equal(0, result.ValidatedMatchData);
        Assert.DoesNotContain(handler.RequestedPaths, path =>
            path.StartsWith("/data/lineups/", StringComparison.Ordinal) ||
            path.StartsWith("/data/events/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task InvalidEventJsonIsWrappedWithSourceRecordContext()
    {
        var handler = new DryRunHandler("not json");
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") };
        var options = new DbContextOptionsBuilder<FootballDbContext>().Options;
        await using var db = new FootballDbContext(options);
        var importer = new StatsBombOpenDataImporter(db, http);

        var rejection = await Assert.ThrowsAsync<ImportDataRejectedException>(() =>
            importer.ImportAllAsync(false, 1, CancellationToken.None, dryRun: true));

        Assert.Equal("match-data", rejection.Stage);
        Assert.Equal("101", rejection.RecordId);
        Assert.Contains("data/events/101.json", rejection.SourceFiles);
    }

    [Theory]
    [InlineData("""[{"id":"00000000-0000-0000-0000-000000000101","period":1,"minute":15,"type":{"name":"Shot"},"shot":{"outcome":{"name":"Goal"}}}]""", "without a team")]
    [InlineData("""[{"id":"00000000-0000-0000-0000-000000000101","period":1,"minute":15,"type":{"name":"Shot"},"shot":{"outcome":{"name":"Goal"}},"team":{"id":1010}},{"id":"00000000-0000-0000-0000-000000000101","period":1,"minute":20,"type":{"name":"Bad Behaviour"},"bad_behaviour":{"card":{"name":"Yellow Card"}},"team":{"id":1011}}]""", "duplicate mapped event ID")]
    public async Task InvalidMappedHighlightsAreRejectedBeforeDatabaseAccess(string eventsJson, string message)
    {
        var handler = new DryRunHandler(eventsJson);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") };
        await using var db = new FootballDbContext(new DbContextOptionsBuilder<FootballDbContext>().Options);
        var importer = new StatsBombOpenDataImporter(db, http);

        var rejection = await Assert.ThrowsAsync<ImportDataRejectedException>(() =>
            importer.ImportAllAsync(false, 1, CancellationToken.None, dryRun: true));

        Assert.Equal("match-data", rejection.Stage);
        Assert.Equal("101", rejection.RecordId);
        Assert.Contains("data/events/101.json", rejection.SourceFiles);
        Assert.Contains(message, rejection.Message);
        Assert.DoesNotContain("/data/events/102.json", handler.RequestedPaths);
    }

    [Fact]
    public async Task MatchWithSameTeamOnBothSidesIsReportedAsRejectedMetadata()
    {
        var handler = new DryRunHandler(useSameTeamForBothSides: true);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") };
        var options = new DbContextOptionsBuilder<FootballDbContext>().Options;
        await using var db = new FootballDbContext(options);
        var importer = new StatsBombOpenDataImporter(db, http);

        var rejection = await Assert.ThrowsAsync<ImportDataRejectedException>(() =>
            importer.ImportAllAsync(false, 1, CancellationToken.None, dryRun: true));

        Assert.Equal("match-metadata", rejection.Stage);
        Assert.Equal("101", rejection.RecordId);
        Assert.Contains("same team for both sides", rejection.Message);
        Assert.DoesNotContain(handler.RequestedPaths, path => path.StartsWith("/data/events/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task MatchWithNegativeScoreIsReportedAsRejectedMetadata()
    {
        var handler = new DryRunHandler(negativeScore: true);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://example.test/") };
        var options = new DbContextOptionsBuilder<FootballDbContext>().Options;
        await using var db = new FootballDbContext(options);
        var importer = new StatsBombOpenDataImporter(db, http);

        var rejection = await Assert.ThrowsAsync<ImportDataRejectedException>(() =>
            importer.ImportAllAsync(false, 1, CancellationToken.None, dryRun: true));

        Assert.Equal("match-metadata", rejection.Stage);
        Assert.Equal("101", rejection.RecordId);
        Assert.Contains("negative score", rejection.Message);
    }

    [Fact]
    public async Task RejectReportWritesStructuredSourceContextWithoutOverwriting()
    {
        var reportPath = Path.Combine(Path.GetTempPath(), $"formation-football-reject-{Guid.NewGuid():N}.json");
        var rejection = new ImportDataRejectedException(
            "match-data",
            ["data/lineups/101.json", "data/events/101.json"],
            "101",
            new JsonException("Invalid JSON."));

        try
        {
            var writtenPath = await ImportRejectReportWriter.WriteAsync(reportPath, rejection, CancellationToken.None);
            using var document = JsonDocument.Parse(await File.ReadAllTextAsync(writtenPath));
            var root = document.RootElement;

            Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
            Assert.Equal("match-data", root.GetProperty("stage").GetString());
            Assert.Equal("101", root.GetProperty("recordId").GetString());
            Assert.Contains(root.GetProperty("sourceFiles").EnumerateArray(),
                file => file.GetString() == "data/events/101.json");
            var originalContents = await File.ReadAllTextAsync(reportPath);
            await Assert.ThrowsAsync<IOException>(() =>
                ImportRejectReportWriter.WriteAsync(reportPath, rejection, CancellationToken.None));
            Assert.Equal(originalContents, await File.ReadAllTextAsync(reportPath));
        }
        finally
        {
            if (File.Exists(reportPath))
                File.Delete(reportPath);
        }
    }

    private sealed class DryRunHandler : HttpMessageHandler
    {
        private readonly string _eventsJson;
        private readonly bool _useSameTeamForBothSides;
        private readonly bool _negativeScore;

        public DryRunHandler(string eventsJson = "[]", bool useSameTeamForBothSides = false, bool negativeScore = false)
        {
            _eventsJson = eventsJson;
            _useSameTeamForBothSides = useSameTeamForBothSides;
            _negativeScore = negativeScore;
        }

        public List<string> RequestedPaths { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            RequestedPaths.Add(path);
            var json = path switch
            {
                "/data/competitions.json" => """
                    [{"competition_id":43,"season_id":3,"competition_name":"Cup","country_name":"International","season_name":"2018","competition_international":true}]
                    """,
                "/data/matches/43/3.json" => JsonSerializer.Serialize(new[] { CreateMatch(101), CreateMatch(102) }),
                "/data/lineups/101.json" or "/data/lineups/102.json" => "[]",
                "/data/events/101.json" or "/data/events/102.json" => _eventsJson,
                _ => throw new InvalidOperationException($"Unexpected request: {path}")
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json)
            });
        }

        private object CreateMatch(int id) => new
        {
            match_id = id,
            match_date = "2018-06-14",
            kick_off = "12:00:00",
            last_updated = "v1",
            home_score = _negativeScore ? -1 : 1,
            away_score = 0,
            home_team = new { home_team_id = id * 10, home_team_name = $"Home {id}" },
            away_team = new
            {
                away_team_id = id * 10 + (_useSameTeamForBothSides ? 0 : 1),
                away_team_name = $"Away {id}"
            }
        };
    }
}
