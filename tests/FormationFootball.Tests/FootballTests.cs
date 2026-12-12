using FormationFootball.Domain;
using FormationFootball.Infrastructure;
using FormationFootball.Api.Middleware;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;

namespace FormationFootball.Tests;

public class FootballTests
{
    [Fact]
    public async Task CorrelationMiddlewarePreservesValidClientId()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = "trace-123";
        var middleware = new CorrelationIdMiddleware(_ =>
        {
            context.Response.StatusCode = StatusCodes.Status200OK;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(context);

        Assert.Equal("trace-123", context.Response.Headers[CorrelationIdMiddleware.HeaderName].ToString());
        Assert.Equal("trace-123", context.TraceIdentifier);
    }

    [Fact]
    public async Task CorrelationMiddlewareGeneratesIdForMissingOrInvalidInput()
    {
        foreach (var invalidId in new string[] { "", new string('x', 65) })
        {
            var context = new DefaultHttpContext();
            if (invalidId.Length > 0)
                context.Request.Headers[CorrelationIdMiddleware.HeaderName] = invalidId;
            var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);

            await middleware.InvokeAsync(context);

            var responseId = context.Response.Headers[CorrelationIdMiddleware.HeaderName].ToString();
            Assert.True(Guid.TryParse(responseId, out _));
            Assert.Equal(responseId, context.TraceIdentifier);
        }
    }

    [Fact]
    public void MatchRulesRejectInvalidParticipantsAndScores()
    {
        var home = Guid.NewGuid();
        var away = Guid.NewGuid();
        Assert.False(MatchRules.IsValid(home, home, "scheduled", null, null));
        Assert.False(MatchRules.IsValid(home, away, "scheduled", 0, 0));
        Assert.False(MatchRules.IsValid(home, away, "finished", 1, null));
        Assert.False(MatchRules.IsValid(home, away, "finished", -1, 0));
        Assert.False(MatchRules.IsValid(home, away, "postponed", 1, 0));
        Assert.False(MatchRules.IsValid(home, away, "cancelled", 0, 0));
        Assert.False(MatchRules.IsValid(home, away, "unknown", null, null));
        Assert.True(MatchRules.IsValid(home, away, "finished", 1, 0));
        Assert.True(MatchRules.IsValid(home, away, "scheduled", null, null));
        Assert.True(MatchRules.IsValid(home, away, "postponed", null, null));
        Assert.True(MatchRules.IsValid(home, away, "cancelled", null, null));
    }

    [Fact]
    public void SeasonRulesAcceptOnlyDefinedStatuses()
    {
        Assert.True(SeasonRules.IsValidStatus("upcoming"));
        Assert.True(SeasonRules.IsValidStatus("active"));
        Assert.True(SeasonRules.IsValidStatus("completed"));
        Assert.False(SeasonRules.IsValidStatus("cancelled"));
    }

    [Fact]
    public void MatchEventRulesAcceptSupportedTypesAndMinutes()
    {
        Assert.True(MatchEventRules.IsValid(MatchEventType.Goal, 15));
        Assert.True(MatchEventRules.IsValid(MatchEventType.YellowCard, 130));
        Assert.False(MatchEventRules.IsValid("substitution", 45));
        Assert.False(MatchEventRules.IsValid(MatchEventType.Goal, -1));
        Assert.True(MatchEventRules.IsValid(MatchEventType.Goal, 131));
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

        var competition = db.Model.FindEntityType(typeof(Competition))!;
        Assert.Contains(competition.GetIndexes(), x =>
            x.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(Competition.Name), nameof(Competition.Id) }));

        var season = db.Model.FindEntityType(typeof(Season))!;
        Assert.Contains(season.GetIndexes(), x =>
            x.Properties.Select(p => p.Name).SequenceEqual(new[]
            {
                nameof(Season.CompetitionId),
                nameof(Season.Status),
                nameof(Season.StartDate),
                nameof(Season.Id)
            }));

        var team = db.Model.FindEntityType(typeof(Team))!;
        Assert.Contains(team.GetIndexes(), x =>
            x.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(Team.Name), nameof(Team.Id) }));

        var player = db.Model.FindEntityType(typeof(Player))!;
        Assert.Contains(player.GetIndexes(), x =>
            x.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(Player.DisplayName), nameof(Player.Id) }));

        var identity = db.Model.FindEntityType(typeof(ExternalIdentity))!;
        Assert.Contains(identity.GetIndexes(), x =>
            x.IsUnique &&
            x.Properties.Select(p => p.Name).SequenceEqual(new[]
            {
                nameof(ExternalIdentity.Source),
                nameof(ExternalIdentity.EntityType),
                nameof(ExternalIdentity.ExternalId)
            }));

        var matchEvent = db.Model.FindEntityType(typeof(MatchEvent))!;
        Assert.Contains(matchEvent.GetIndexes(), x =>
            x.Properties.Select(p => p.Name).SequenceEqual(new[]
            {
                nameof(MatchEvent.MatchId),
                nameof(MatchEvent.Minute),
                nameof(MatchEvent.Id)
            }));
    }
}
