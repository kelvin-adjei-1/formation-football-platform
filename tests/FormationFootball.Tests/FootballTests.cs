using FormationFootball.Domain;
using FormationFootball.Infrastructure;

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
}
