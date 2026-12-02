namespace FormationFootball.Domain;

public sealed class Competition
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string CountryCode { get; set; }
}

public sealed class Season
{
    public Guid Id { get; set; }
    public Guid CompetitionId { get; set; }
    public required string Name { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
}

public sealed class Team
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
}

public sealed class Match
{
    public Guid Id { get; set; }
    public Guid SeasonId { get; set; }
    public Guid HomeTeamId { get; set; }
    public Guid AwayTeamId { get; set; }
    public DateTime KickoffUtc { get; set; }
    public required string Status { get; set; }
    public int? HomeScore { get; set; }
    public int? AwayScore { get; set; }
    public required Team HomeTeam { get; set; }
    public required Team AwayTeam { get; set; }
}

public static class MatchRules
{
    public static bool IsValid(Guid homeTeamId, Guid awayTeamId, string status, int? homeScore, int? awayScore) =>
        homeTeamId != awayTeamId &&
        ((status == "scheduled" && homeScore is null && awayScore is null) ||
         (status == "finished" && homeScore >= 0 && awayScore >= 0));
}
