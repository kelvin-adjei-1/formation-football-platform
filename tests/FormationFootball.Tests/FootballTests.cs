using FormationFootball.Domain;
using FormationFootball.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FormationFootball.Tests;

public class FootballTests
{
    [Fact]
    public void MatchRulesRejectInvalidParticipantsAndScores()
    {
        var home = Guid.NewGuid();
        var away = Guid.NewGuid();
        Assert.False(MatchRules.IsValid(home, home, "scheduled", null, null));
        Assert.False(MatchRules.IsValid(home, away, "scheduled", 0, 0));
        Assert.False(MatchRules.IsValid(home, away, "finished", 1, null));
        Assert.False(MatchRules.IsValid(home, away, "finished", -1, 0));
        Assert.True(MatchRules.IsValid(home, away, "finished", 1, 0));
        Assert.True(MatchRules.IsValid(home, away, "scheduled", null, null));
    }

    [Fact]
    public void CursorRoundTripsAndRejectsMalformedValues()
    {
        var kickoff = new DateTime(2026, 12, 1, 19, 0, 0, DateTimeKind.Utc);
        var id = Guid.NewGuid();
        Assert.Equal((kickoff, id), MatchCursor.Decode(MatchCursor.Encode(kickoff, id)));
        Assert.Throws<ArgumentException>(() => MatchCursor.Decode("not-a-cursor"));
    }

    [Fact]
    public void CanonicalModelEnforcesTeamSeasonAndExternalIdentityUniqueness()
    {
        var options = new DbContextOptionsBuilder<FootballDbContext>()
            .UseNpgsql("Host=localhost;Database=football")
            .Options;
        using var db = new FootballDbContext(options);

        var teamSeason = db.Model.FindEntityType(typeof(TeamSeason))!;
        Assert.Equal(
            new[] { nameof(TeamSeason.TeamId), nameof(TeamSeason.SeasonId) },
            teamSeason.FindPrimaryKey()!.Properties.Select(x => x.Name));
        Assert.Contains(teamSeason.GetIndexes(), x =>
            x.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(TeamSeason.SeasonId) }));

        var identity = db.Model.FindEntityType(typeof(ExternalIdentity))!;
        Assert.Contains(identity.GetIndexes(), x =>
            x.IsUnique &&
            x.Properties.Select(p => p.Name).SequenceEqual(new[]
            {
                nameof(ExternalIdentity.Source),
                nameof(ExternalIdentity.EntityType),
                nameof(ExternalIdentity.ExternalId)
            }));
    }
}
