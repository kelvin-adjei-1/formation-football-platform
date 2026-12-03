using System.Globalization;
using FormationFootball.Application;
using FormationFootball.Domain;
using FormationFootball.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("Football")
    ?? throw new InvalidOperationException("Set ConnectionStrings__Football to a PostgreSQL connection string.");
builder.Services.AddDbContext<FootballDbContext>(options => options.UseNpgsql(connection));
builder.Services.AddScoped<IFootballQueries, FootballQueries>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins("http://localhost:4200").AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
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
});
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
});
app.MapGet("/api/v1/seasons", async (Guid? competitionId, string? status, string? cursor, int? pageSize, IFootballQueries queries, CancellationToken ct) =>
{
    var size = pageSize ?? 20;
    if (size is < 1 or > 100)
        return Results.Problem(statusCode: 400, title: "Invalid page size", detail: "pageSize must be between 1 and 100.");
    if (status is not null && !SeasonRules.IsValidStatus(status))
        return Results.Problem(statusCode: 400, title: "Invalid season status", detail: "status must be upcoming, active, or completed.");
    if (cursor is not null)
    {
        try { CatalogCursor.DecodeSeason(cursor); }
        catch (ArgumentException)
        {
            return Results.Problem(statusCode: 400, title: "Invalid cursor", detail: "Use a cursor returned by the seasons endpoint.");
        }
    }
    return Results.Ok(await queries.Seasons(competitionId, status, cursor, size, ct));
});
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
});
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
});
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
});
app.MapGet("/api/v1/matches/{id:guid}", async (Guid id, IFootballQueries queries, CancellationToken ct) =>
{
    var match = await queries.Match(id, ct);
    return match is null
        ? Results.Problem(statusCode: 404, title: "Match not found", detail: $"No match exists with ID '{id}'.")
        : Results.Ok(match);
});
app.Run();

internal static class ApiQueryParsing
{
    public static bool TryParseUtcInstant(string value, out DateTime utc)
    {
        utc = default;
        var hasExplicitOffset = value.EndsWith("Z", StringComparison.OrdinalIgnoreCase) ||
            (value.Length >= 6 && (value[^6] is '+' or '-') && value[^3] == ':');
        if (!value.Contains('T') || !hasExplicitOffset ||
            !DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var instant))
            return false;

        utc = instant.UtcDateTime;
        return true;
    }
}
