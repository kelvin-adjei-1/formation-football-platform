using System.Text.Json;
using FormationFootball.Domain;
using FormationFootball.Ingestion.Worker;

namespace FormationFootball.Tests;

public sealed class StatsBombOpenDataTests
{
    [Theory]
    [InlineData("""{"type":{"name":"Shot"},"shot":{"outcome":{"name":"Goal"}}}""")]
    [InlineData("""{"type":{"name":"Own Goal For"}}""")]
    public void MapsScoredGoals(string json)
    {
        using var document = JsonDocument.Parse(json);

        Assert.True(StatsBombEventMapper.TryMap(document.RootElement, out var type, out var detail));
        Assert.Equal(MatchEventType.Goal, type);
        Assert.Equal("Goal", detail);
    }

    [Theory]
    [InlineData("""{"type":{"name":"Foul Committed"},"foul_committed":{"card":{"name":"Yellow Card"}}}""")]
    [InlineData("""{"type":{"name":"Bad Behaviour"},"bad_behaviour":{"card":{"name":"Yellow Card"}}}""")]
    [InlineData("""{"type":{"name":"Foul Committed"},"foul_committed":{"card":{"name":"Second Yellow"}}}""")]
    public void MapsYellowCards(string json)
    {
        using var document = JsonDocument.Parse(json);

        Assert.True(StatsBombEventMapper.TryMap(document.RootElement, out var type, out var detail));
        Assert.Equal(MatchEventType.YellowCard, type);
        Assert.Contains("Yellow", detail);
    }

    [Theory]
    [InlineData("""{"type":{"name":"Shot"},"shot":{"outcome":{"name":"Saved"}}}""")]
    [InlineData("""{"type":{"name":"Foul Committed"},"foul_committed":{"card":{"name":"Red Card"}}}""")]
    [InlineData("""{"type":{"name":"Pass"}}""")]
    [InlineData("""{"type":{"name":"Shot"},"shot":{"outcome":{"name":"Goal"}},"period":5}""")]
    public void IgnoresEventsOutsideTheTimeline(string json)
    {
        using var document = JsonDocument.Parse(json);

        Assert.False(StatsBombEventMapper.TryMap(document.RootElement, out _, out _));
    }
}
