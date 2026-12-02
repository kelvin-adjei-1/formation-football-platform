using FormationFootball.Domain;
using FormationFootball.Infrastructure;
using Microsoft.EntityFrameworkCore;

var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Football")
    ?? throw new InvalidOperationException("Set ConnectionStrings__Football to a PostgreSQL connection string.");
var options = new DbContextOptionsBuilder<FootballDbContext>().UseNpgsql(connection).Options;
await using var db = new FootballDbContext(options);
await using var transaction = await db.Database.BeginTransactionAsync();

var competitionId = Guid.Parse("10000000-0000-0000-0000-000000000001");
var seasonId = Guid.Parse("20000000-0000-0000-0000-000000000001");
var homeId = Guid.Parse("30000000-0000-0000-0000-000000000001");
var awayId = Guid.Parse("30000000-0000-0000-0000-000000000002");
var matchId = Guid.Parse("40000000-0000-0000-0000-000000000001");
var playerId = Guid.Parse("50000000-0000-0000-0000-000000000001");

if (!await db.Competitions.AnyAsync(x => x.Id == competitionId))
    db.Competitions.Add(new Competition { Id = competitionId, Name = "Demo Premier League", CountryCode = "GB" });
if (!await db.Seasons.AnyAsync(x => x.Id == seasonId))
    db.Seasons.Add(new Season { Id = seasonId, CompetitionId = competitionId, Name = "2026/27", StartDate = new(2026, 8, 1), EndDate = new(2027, 5, 31) });
var home = await db.Teams.FindAsync(homeId);
if (home is null) db.Teams.Add(home = new Team { Id = homeId, Name = "North City" });
var away = await db.Teams.FindAsync(awayId);
if (away is null) db.Teams.Add(away = new Team { Id = awayId, Name = "Rovers" });
if (!await db.TeamSeasons.AnyAsync(x => x.TeamId == homeId && x.SeasonId == seasonId))
    db.TeamSeasons.Add(new TeamSeason { TeamId = homeId, SeasonId = seasonId });
if (!await db.TeamSeasons.AnyAsync(x => x.TeamId == awayId && x.SeasonId == seasonId))
    db.TeamSeasons.Add(new TeamSeason { TeamId = awayId, SeasonId = seasonId });
if (!await db.Players.AnyAsync(x => x.Id == playerId))
    db.Players.Add(new Player { Id = playerId, DisplayName = "Alex Example" });
if (!await db.Matches.AnyAsync(x => x.Id == matchId))
    db.Matches.Add(new Match
    {
        Id = matchId, SeasonId = seasonId, HomeTeamId = homeId, AwayTeamId = awayId,
        HomeTeam = home, AwayTeam = away, KickoffUtc = new DateTime(2026, 12, 1, 19, 0, 0, DateTimeKind.Utc),
        Status = "scheduled"
    });
foreach (var (entityType, externalId, canonicalId) in new[]
{
    ("competition", "competition-1", competitionId),
    ("season", "season-1", seasonId),
    ("team", "team-1", homeId),
    ("team", "team-2", awayId),
    ("player", "player-1", playerId),
    ("match", "match-1", matchId)
})
{
    if (!await db.ExternalIdentities.AnyAsync(x =>
            x.Source == "demo" && x.EntityType == entityType && x.ExternalId == externalId))
        db.ExternalIdentities.Add(new ExternalIdentity
        {
            Source = "demo",
            EntityType = entityType,
            ExternalId = externalId,
            CanonicalId = canonicalId
        });
}
await db.SaveChangesAsync();
await transaction.CommitAsync();
Console.WriteLine("Synthetic demo data loaded. Re-running does not duplicate records.");
