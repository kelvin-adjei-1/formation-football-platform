using System.Net;
using System.Text.Json;
using FormationFootball.Application;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace FormationFootball.Tests;

public sealed class ApiContractTests
{
    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task InvalidQueriesReturnProblemDetailsWithoutRunningQueries(string environment)
    {
        await using var app = await StartApi(new StubQueries(), environment);
        using var client = CreateClient(app);
        string[] paths =
        [
            "/api/v1/competitions?pageSize=wrong",
            "/api/v1/seasons?pageSize=0",
            "/api/v1/teams?pageSize=101",
            "/api/v1/players?pageSize=999999999999",
            "/api/v1/matches?pageSize=-1",
            "/api/v1/seasons?competitionId=bad",
            "/api/v1/teams?competitionId=bad",
            "/api/v1/teams?seasonId=bad",
            "/api/v1/matches?seasonId=bad",
            "/api/v1/matches?teamId=bad",
            "/api/v1/competitions?active=maybe",
            "/api/v1/seasons?status=bad",
            "/api/v1/matches?status=bad",
            "/api/v1/matches?from=2020-1-01T10:00Z",
            "/api/v1/matches?from=2020-01-01T10:00:00",
            "/api/v1/matches?from=2020-01-01T10:00Z&to=2020-01-01T10:00Z",
            "/api/v1/matches?cursor=invalid",
        ];
        foreach (var path in paths)
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            using var problem = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
            Assert.Equal(400, problem.RootElement.GetProperty("status").GetInt32());
            Assert.False(string.IsNullOrWhiteSpace(problem.RootElement.GetProperty("title").GetString()));
            Assert.True(response.Headers.Contains("X-Correlation-ID"));
        }
    }

    [Fact]
    public async Task MatchListPassesValidatedFiltersAndReturnsPageContract()
    {
        var queries = new StubQueries();
        await using var app = await StartApi(queries);
        using var client = CreateClient(app);
        var season = Guid.NewGuid();
        var team = Guid.NewGuid();
        using var response = await client.GetAsync(
            $"/api/v1/matches?seasonId={season}&teamId={team}&status=finished&from=2026-12-15T07%3A00%3A00-05%3A00&pageSize=100");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var page = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal(JsonValueKind.Array, page.RootElement.GetProperty("items").ValueKind);
        Assert.Equal(JsonValueKind.Null, page.RootElement.GetProperty("nextCursor").ValueKind);
        Assert.Equal(season, queries.SeasonId);
        Assert.Equal(team, queries.TeamId);
        Assert.Equal("finished", queries.Status);
        Assert.Equal(new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc), queries.FromUtc);
        Assert.Equal(100, queries.PageSize);

        using var defaultResponse = await client.GetAsync("/api/v1/matches");
        Assert.Equal(HttpStatusCode.OK, defaultResponse.StatusCode);
        Assert.Equal(20, queries.PageSize);
    }

    [Fact]
    public async Task MissingMatchAndEventsReturnDocumentedNotFoundProblems()
    {
        await using var app = await StartApi(new StubQueries());
        using var client = CreateClient(app);
        var id = Guid.NewGuid();
        foreach (var path in new[] { $"/api/v1/matches/{id}", $"/api/v1/matches/{id}/events" })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            using var problem = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
            Assert.Equal(404, problem.RootElement.GetProperty("status").GetInt32());
        }
    }

    [Fact]
    public async Task OpenApiPreservesTypedQueryParameters()
    {
        await using var app = await StartApi(new StubQueries(), "Development");
        using var client = CreateClient(app);
        using var response = await client.GetAsync("/openapi/v1.json");
        response.EnsureSuccessStatusCode();
        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var parameters = document.RootElement.GetProperty("paths").GetProperty("/api/v1/teams")
            .GetProperty("get").GetProperty("parameters").EnumerateArray().ToArray();
        var size = parameters.Single(parameter => parameter.GetProperty("name").GetString() == "pageSize");
        var season = parameters.Single(parameter => parameter.GetProperty("name").GetString() == "seasonId");
        Assert.Contains(size.GetProperty("schema").GetProperty("type").EnumerateArray(),
            type => type.GetString() == "integer");
        Assert.Equal("uuid", season.GetProperty("schema").GetProperty("format").GetString());
    }

    private static async Task<WebApplication> StartApi(StubQueries queries, string environment = "Production")
    {
        var app = global::ApiHost.Build(
            ["--ConnectionStrings:Football=Host=localhost;Database=unused", $"--environment={environment}"],
            builder => builder.Services.AddSingleton<IFootballQueries>(queries));
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        return app;
    }

    private static HttpClient CreateClient(WebApplication app)
    {
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return new HttpClient { BaseAddress = new Uri(address) };
    }

    private sealed class StubQueries : IFootballQueries
    {
        public Guid? SeasonId { get; private set; }
        public Guid? TeamId { get; private set; }
        public string? Status { get; private set; }
        public DateTime? FromUtc { get; private set; }
        public int PageSize { get; private set; }

        public Task<Page<MatchDto>> Matches(Guid? seasonId, Guid? teamId, string? status, DateTime? fromUtc,
            DateTime? toUtc, string? cursor, int pageSize, CancellationToken cancellationToken)
        {
            (SeasonId, TeamId, Status, FromUtc, PageSize) = (seasonId, teamId, status, fromUtc, pageSize);
            return Task.FromResult(new Page<MatchDto>([], null));
        }

        public Task<MatchDetailDto?> MatchDetail(Guid id, CancellationToken cancellationToken) => Task.FromResult<MatchDetailDto?>(null);
        public Task<string?> StatsBombEvents(Guid matchId, CancellationToken cancellationToken) => Task.FromResult<string?>(null);
        public Task<Page<CompetitionDto>> Competitions(string? country, string? type, bool? active, string? cursor, int pageSize, CancellationToken cancellationToken) => throw new InvalidOperationException("Unexpected query");
        public Task<CompetitionDto?> Competition(Guid id, CancellationToken cancellationToken) => throw new InvalidOperationException("Unexpected query");
        public Task<Page<SeasonDto>> Seasons(Guid? competitionId, string? status, string? cursor, int pageSize, CancellationToken cancellationToken) => throw new InvalidOperationException("Unexpected query");
        public Task<SeasonOverviewDto?> SeasonOverview(Guid id, CancellationToken cancellationToken) => throw new InvalidOperationException("Unexpected query");
        public Task<Page<TeamCatalogDto>> Teams(Guid? seasonId, Guid? competitionId, string? country, string? query, string? cursor, int pageSize, CancellationToken cancellationToken) => throw new InvalidOperationException("Unexpected query");
        public Task<TeamDetailDto?> Team(Guid id, CancellationToken cancellationToken) => throw new InvalidOperationException("Unexpected query");
        public Task<TeamHistoryDto?> TeamHistory(Guid id, CancellationToken cancellationToken) => throw new InvalidOperationException("Unexpected query");
        public Task<Page<PlayerCatalogDto>> Players(string? query, string? cursor, int pageSize, CancellationToken cancellationToken) => throw new InvalidOperationException("Unexpected query");
        public Task<PlayerDetailDto?> Player(Guid id, CancellationToken cancellationToken) => throw new InvalidOperationException("Unexpected query");
        public Task<PlayerHighlightsDto?> PlayerHighlights(Guid id, CancellationToken cancellationToken) => throw new InvalidOperationException("Unexpected query");
        public Task<MatchDto?> Match(Guid id, CancellationToken cancellationToken) => throw new InvalidOperationException("Unexpected query");
    }
}
