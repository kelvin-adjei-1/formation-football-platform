using System.Globalization;
using FormationFootball.Application;
using FormationFootball.Domain;
using FormationFootball.Infrastructure;
using FormationFootball.Api.Middleware;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http.HttpResults;
using System.Text.RegularExpressions;

var app = ApiHost.Build(args);
app.Run();

internal static class ApiHost
{
    public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        var connection = builder.Configuration.GetConnectionString("Football")
            ?? throw new InvalidOperationException("Set ConnectionStrings__Football to a PostgreSQL connection string.");
        builder.Services.AddDbContext<FootballDbContext>(options => options.UseNpgsql(connection));
        builder.Services.AddScoped<IFootballQueries, FootballQueries>();
        builder.Services.AddProblemDetails();
        builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
        builder.Services.AddOpenApi();
        builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
            policy.WithOrigins("http://localhost:4200").AllowAnyHeader().AllowAnyMethod()));
        configure?.Invoke(builder);

        var app = builder.Build();
        app.UseCorrelationId();
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        if (app.Environment.IsDevelopment())
        {
            app.UseCors();
            app.MapOpenApi();
        }

        app.MapGet("/api/v1/competitions", async (
            string? country,
            string? type,
            string? active,
            string? cursor,
            int? pageSize,
            IFootballQueries queries,
            CancellationToken ct) =>
        {
            var size = pageSize ?? 20;
            if (size is < 1 or > 100)
                return Results.Problem(statusCode: 400, title: "Invalid page size", detail: "pageSize must be between 1 and 100.");
            bool? activeFilter = null;
            if (active is not null)
            {
                if (!bool.TryParse(active, out var parsedActive))
                    return Results.Problem(statusCode: 400, title: "Invalid active filter", detail: "active must be true or false.");
                activeFilter = parsedActive;
            }
            if (cursor is not null)
            {
                try { CatalogCursor.DecodeCompetition(cursor); }
                catch (ArgumentException)
                {
                    return Results.Problem(statusCode: 400, title: "Invalid cursor", detail: "Use a cursor returned by the competitions endpoint.");
                }
            }
            return Results.Ok(await queries.Competitions(country, type, activeFilter, cursor, size, ct));
        })
            .WithName("ListCompetitions")
            .WithTags("Competitions")
            .WithSummary("List competitions")
            .WithDescription("Returns competitions ordered by name and ID. Optional country, type, and active filters use exact matches.")
            .Produces<Page<CompetitionDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);
        app.MapGet("/api/v1/competitions/{id:guid}", async (Guid id, IFootballQueries queries, CancellationToken ct) =>
        {
            var competition = await queries.Competition(id, ct);
            return competition is null
                ? Results.Problem(statusCode: 404, title: "Competition not found", detail: $"No competition exists with ID '{id}'.")
                : Results.Ok(new CompetitionDetailDto(
                    competition.Id,
                    competition.Name,
                    competition.CountryCode,
                    competition.Type,
                    competition.IsActive,
                    $"/api/v1/seasons?competitionId={competition.Id:D}"));
        })
            .WithName("GetCompetitionById")
            .WithTags("Competitions")
            .WithSummary("Get a competition by ID")
            .WithDescription("Returns a competition profile and its seasons URL, or 404 when it does not exist.")
            .Produces<CompetitionDetailDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);
        app.MapGet("/api/v1/seasons", async (Guid? competitionId, string? status, string? cursor, int? pageSize, IFootballQueries queries, CancellationToken ct) =>
        {
            var size = pageSize ?? 20;
            if (size is < 1 or > 100)
                return Results.Problem(statusCode: 400, title: "Invalid page size", detail: "pageSize must be between 1 and 100.");
            if (status is not null && !SeasonRules.IsValidStatus(status))
                return Results.Problem(statusCode: 400, title: "Invalid season status", detail: "status must be upcoming, active, completed, or unknown.");
            if (cursor is not null)
            {
                try { CatalogCursor.DecodeSeason(cursor); }
                catch (ArgumentException)
                {
                    return Results.Problem(statusCode: 400, title: "Invalid cursor", detail: "Use a cursor returned by the seasons endpoint.");
                }
            }
            return Results.Ok(await queries.Seasons(competitionId, status, cursor, size, ct));
        })
            .WithName("ListSeasons")
            .WithTags("Seasons")
            .WithSummary("List seasons")
            .WithDescription("Returns seasons ordered by descending start date and ID. Supports competition and status filters.")
            .Produces<Page<SeasonDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);
        app.MapGet("/api/v1/seasons/{id:guid}", async Task<Results<Ok<SeasonOverviewDto>, ProblemHttpResult>> (
            Guid id, IFootballQueries queries, CancellationToken ct) =>
        {
            var season = await queries.SeasonOverview(id, ct);
            return season is null
                ? TypedResults.Problem(statusCode: 404, title: "Season not found")
                : TypedResults.Ok(season);
        })
            .WithName("GetSeasonOverview").WithTags("Seasons").WithSummary("Get a season and its available stages and matches")
            .WithDescription("Returns source-provided stages and available matches; does not infer a table or competition rules.")
            .Produces<SeasonOverviewDto>(StatusCodes.Status200OK).ProducesProblem(StatusCodes.Status404NotFound);
        app.MapGet("/api/v1/teams", async (
            Guid? seasonId,
            Guid? competitionId,
            string? country,
            string? q,
            string? cursor,
            int? pageSize,
            IFootballQueries queries,
            CancellationToken ct) =>
        {
            var size = pageSize ?? 20;
            if (size is < 1 or > 100)
                return Results.Problem(statusCode: 400, title: "Invalid page size", detail: "pageSize must be between 1 and 100.");
            if (cursor is not null)
            {
                try { CatalogCursor.DecodeTeam(cursor); }
                catch (ArgumentException)
                {
                    return Results.Problem(statusCode: 400, title: "Invalid cursor", detail: "Use a cursor returned by the teams endpoint.");
                }
            }
            return Results.Ok(await queries.Teams(seasonId, competitionId, country, q, cursor, size, ct));
        })
            .WithName("ListTeams")
            .WithTags("Teams")
            .WithSummary("List teams")
            .WithDescription("Returns teams ordered by name and ID. Supports season, competition, exact country, and case-insensitive name filters.")
            .Produces<Page<TeamCatalogDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);
        app.MapGet("/api/v1/teams/{id:guid}", async Task<Results<Ok<TeamDetailDto>, ProblemHttpResult>> (
            Guid id,
            IFootballQueries queries,
            CancellationToken ct) =>
        {
            var team = await queries.Team(id, ct);
            if (team is null)
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status404NotFound,
                    title: "Team not found",
                    detail: $"No team exists with ID '{id}'.");

            return TypedResults.Ok(team);
        })
            .WithName("GetTeamById")
            .WithTags("Teams")
            .WithSummary("Get a team by ID")
            .WithDescription("Returns the canonical team profile fields, or 404 when the team does not exist.")
            .Produces<TeamDetailDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);
        app.MapGet("/api/v1/teams/{id:guid}/history", async Task<Results<Ok<TeamHistoryDto>, ProblemHttpResult>> (
            Guid id, IFootballQueries queries, CancellationToken ct) =>
        {
            var history = await queries.TeamHistory(id, ct);
            return history is null ? TypedResults.Problem(statusCode: 404, title: "Team not found") : TypedResults.Ok(history);
        })
            .WithName("GetTeamHistory").WithTags("Teams").WithSummary("Get historical team participation and recent matches")
            .Produces<TeamHistoryDto>(StatusCodes.Status200OK).ProducesProblem(StatusCodes.Status404NotFound);
        app.MapGet("/api/v1/players", async (
            string? q,
            string? cursor,
            int? pageSize,
            IFootballQueries queries,
            CancellationToken ct) =>
        {
            var size = pageSize ?? 20;
            if (size is < 1 or > 100)
                return Results.Problem(statusCode: 400, title: "Invalid page size", detail: "pageSize must be between 1 and 100.");
            if (cursor is not null)
            {
                try { CatalogCursor.DecodePlayer(cursor); }
                catch (ArgumentException)
                {
                    return Results.Problem(statusCode: 400, title: "Invalid cursor", detail: "Use a cursor returned by the players endpoint.");
                }
            }
            return Results.Ok(await queries.Players(q, cursor, size, ct));
        })
            .WithName("ListPlayers")
            .WithTags("Players")
            .WithSummary("List players")
            .WithDescription("Returns players ordered by display name and ID, optionally filtered by a case-insensitive name substring.")
            .Produces<Page<PlayerCatalogDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);
        app.MapGet("/api/v1/players/{id:guid}", async Task<Results<Ok<PlayerDetailDto>, ProblemHttpResult>> (
            Guid id,
            IFootballQueries queries,
            CancellationToken ct) =>
        {
            var player = await queries.Player(id, ct);
            if (player is null)
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status404NotFound,
                    title: "Player not found",
                    detail: $"No player exists with ID '{id}'.");

            return TypedResults.Ok(player);
        })
            .WithName("GetPlayerById")
            .WithTags("Players")
            .WithSummary("Get a player by ID")
            .WithDescription("Returns the canonical player profile fields, or 404 when the player does not exist.")
            .Produces<PlayerDetailDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);
        app.MapGet("/api/v1/players/{id:guid}/highlights", async Task<Results<Ok<PlayerHighlightsDto>, ProblemHttpResult>> (
            Guid id, IFootballQueries queries, CancellationToken ct) =>
        {
            var highlights = await queries.PlayerHighlights(id, ct);
            return highlights is null ? TypedResults.Problem(statusCode: 404, title: "Player not found") : TypedResults.Ok(highlights);
        })
            .WithName("GetPlayerHighlights").WithTags("Players").WithSummary("Get recorded player highlight totals")
            .WithDescription("Totals include only imported goal and yellow-card events, not complete career statistics or appearances.")
            .Produces<PlayerHighlightsDto>(StatusCodes.Status200OK).ProducesProblem(StatusCodes.Status404NotFound);
        app.MapGet("/api/v1/matches", async (
            Guid? seasonId,
            string? teamId,
            string? status,
            [FromQuery(Name = "from")] string? fromValue,
            [FromQuery(Name = "to")] string? toValue,
            string? cursor,
            int? pageSize,
            IFootballQueries queries,
            CancellationToken ct) =>
        {
            var size = pageSize ?? 20;
            if (size is < 1 or > 100)
                return Results.Problem(statusCode: 400, title: "Invalid page size", detail: "pageSize must be between 1 and 100.");
            Guid? parsedTeamId = null;
            if (teamId is not null)
            {
                if (!Guid.TryParse(teamId, out var teamGuid))
                    return Results.Problem(statusCode: 400, title: "Invalid team ID", detail: "teamId must be a UUID.");
                parsedTeamId = teamGuid;
            }
            if (status is not null &&
                status is not (MatchStatus.Scheduled or MatchStatus.Postponed or MatchStatus.Cancelled or MatchStatus.Finished))
                return Results.Problem(statusCode: 400, title: "Invalid match status", detail: "status must be scheduled, postponed, cancelled, or finished.");
            DateTime? fromUtc = null;
            if (fromValue is not null)
            {
                if (!ApiQueryParsing.TryParseUtcInstant(fromValue, out var parsedFrom))
                    return Results.Problem(statusCode: 400, title: "Invalid date range", detail: "from must be an ISO 8601 timestamp with an explicit UTC offset.");
                fromUtc = parsedFrom;
            }
            DateTime? toUtc = null;
            if (toValue is not null)
            {
                if (!ApiQueryParsing.TryParseUtcInstant(toValue, out var parsedTo))
                    return Results.Problem(statusCode: 400, title: "Invalid date range", detail: "to must be an ISO 8601 timestamp with an explicit UTC offset.");
                toUtc = parsedTo;
            }
            if (fromUtc.HasValue && toUtc.HasValue && fromUtc.Value >= toUtc.Value)
                return Results.Problem(statusCode: 400, title: "Invalid date range", detail: "from must be earlier than to.");
            if (cursor is not null)
            {
                try { MatchCursor.Decode(cursor); }
                catch (ArgumentException)
                {
                    return Results.Problem(statusCode: 400, title: "Invalid cursor", detail: "Use a cursor returned by the matches endpoint.");
                }
            }
            return Results.Ok(await queries.Matches(seasonId, parsedTeamId, status, fromUtc, toUtc, cursor, size, ct));
        })
            .WithName("ListMatches")
            .WithTags("Matches")
            .WithSummary("List matches")
            .WithDescription("Orders matches by kickoff when known, otherwise by source date and time. UTC range filters exclude matches with unknown UTC kickoff.")
            .Produces<Page<MatchDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);
        app.MapGet("/api/v1/matches/{id:guid}", async (Guid id, IFootballQueries queries, CancellationToken ct) =>
        {
            var match = await queries.MatchDetail(id, ct);
            return match is null
                ? Results.Problem(statusCode: 404, title: "Match not found", detail: $"No match exists with ID '{id}'.")
                : Results.Ok(match);
        })
            .WithName("GetMatchById")
            .WithTags("Matches")
            .WithSummary("Get a match by ID")
            .WithDescription("Returns a match with canonical home and away teams, an event timeline, derived player summaries, and an optional score, or 404 when absent.")
            .Produces<MatchDetailDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);
        app.MapGet("/api/v1/matches/{id:guid}/events", async (Guid id, IFootballQueries queries, CancellationToken ct) =>
        {
            var events = await queries.StatsBombEvents(id, ct);
            return events is null
                ? Results.Problem(statusCode: 404, title: "StatsBomb events unavailable", detail: "The complete event file has not been imported for this match.")
                : Results.Content(events, "application/json");
        })
            .WithName("GetStatsBombEvents")
            .WithTags("Matches")
            .WithSummary("Get the complete StatsBomb event array")
            .Produces(StatusCodes.Status200OK, contentType: "application/json")
            .ProducesProblem(StatusCodes.Status404NotFound);
        return app;
    }
}

internal static class ApiQueryParsing
{
    public static bool TryParseUtcInstant(string value, out DateTime utc)
    {
        utc = default;
        if (!Regex.IsMatch(value, @"\A[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}(?::[0-9]{2}(?:\.[0-9]{1,7})?)?(?:[Zz]|[+-][0-9]{2}:[0-9]{2})\z", RegexOptions.CultureInvariant) ||
            !DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var instant))
            return false;

        utc = instant.UtcDateTime;
        return true;
    }
}
