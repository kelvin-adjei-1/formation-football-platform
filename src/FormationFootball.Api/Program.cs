using FormationFootball.Application;
using FormationFootball.Domain;
using FormationFootball.Infrastructure;
using Microsoft.EntityFrameworkCore;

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

app.MapGet("/api/v1/competitions", async (IFootballQueries queries, CancellationToken ct) =>
    Results.Ok(await queries.Competitions(ct)));
app.MapGet("/api/v1/seasons", async (Guid? competitionId, string? status, IFootballQueries queries, CancellationToken ct) =>
{
    if (status is not null && !SeasonRules.IsValidStatus(status))
        return Results.Problem(statusCode: 400, title: "Invalid season status", detail: "status must be upcoming, active, or completed.");
    return Results.Ok(await queries.Seasons(competitionId, status, ct));
});
app.MapGet("/api/v1/matches", async (Guid? seasonId, string? cursor, int? pageSize, IFootballQueries queries, CancellationToken ct) =>
{
    var size = pageSize ?? 20;
    if (size is < 1 or > 100)
        return Results.Problem(statusCode: 400, title: "Invalid page size", detail: "pageSize must be between 1 and 100.");
    if (cursor is not null)
    {
        try { MatchCursor.Decode(cursor); }
        catch (ArgumentException)
        {
            return Results.Problem(statusCode: 400, title: "Invalid cursor", detail: "Use a cursor returned by the matches endpoint.");
        }
    }
    return Results.Ok(await queries.Matches(seasonId, cursor, size, ct));
});
app.Run();
