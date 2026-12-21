namespace FormationFootball.Tests;

public sealed class ApiQueryParsingTests
{
    [Theory]
    [InlineData("2026-12-15T12:00:00Z")]
    [InlineData("2026-12-15T07:00:00-05:00")]
    [InlineData("2026-12-15T13:00:00+01:00")]
    [InlineData("2026-12-15T12:00Z")]
    [InlineData("2026-12-15T12:00:00.0000000Z")]
    public void ParsesExplicitUtcOffsetsAndNormalizesToUtc(string value)
    {
        var result = TryParse(value, out var utc);

        Assert.True(result);
        Assert.Equal(DateTimeKind.Utc, utc.Kind);
        Assert.Equal(new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc), utc);
    }

    [Theory]
    [InlineData("2026-12-15T12:00:00")]
    [InlineData("2026-12-15 12:00:00Z")]
    [InlineData("2026-12-15T12:00:00+0000")]
    [InlineData("2026-1-15T12:00:00Z")]
    [InlineData("2026-12-15T12:00:00.12345678Z")]
    [InlineData("2026-12-15T12:00:00Z\n")]
    [InlineData("not-a-date")]
    public void RejectsMissingOrMalformedExplicitOffsets(string value)
    {
        Assert.False(TryParse(value, out _));
    }

    private static bool TryParse(string value, out DateTime utc)
        => global::ApiQueryParsing.TryParseUtcInstant(value, out utc);
}
