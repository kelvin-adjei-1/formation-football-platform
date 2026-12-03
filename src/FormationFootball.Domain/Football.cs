namespace FormationFootball.Domain;

public interface IAuditedRecord
{
    DateTimeOffset CreatedAtUtc { get; set; }
    DateTimeOffset UpdatedAtUtc { get; set; }
}

public static class SeasonStatus
{
    public const string Upcoming = "upcoming";
    public const string Active = "active";
    public const string Completed = "completed";
}

public static class MatchStatus
{
    public const string Scheduled = "scheduled";
    public const string Postponed = "postponed";
    public const string Cancelled = "cancelled";
    public const string Finished = "finished";
}

public sealed class Competition : IAuditedRecord
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public string? ShortName { get; set; }
    public required string CountryCode { get; set; }
    public string? Type { get; set; }
    public string? Gender { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class Season : IAuditedRecord
{
    public Guid Id { get; set; }
    public Guid CompetitionId { get; set; }
    public required string Name { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string Status { get; set; } = SeasonStatus.Active;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class Team : IAuditedRecord
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public string NormalizedName { get; private set; } = null!;
    public string? ShortName { get; set; }
    public string? CountryCode { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class Player : IAuditedRecord
{
    public Guid Id { get; set; }
    public required string DisplayName { get; set; }
    public string NormalizedDisplayName { get; private set; } = null!;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? NationalityCode { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class TeamSeason : IAuditedRecord
{
    public Guid TeamId { get; set; }
    public Guid SeasonId { get; set; }
    public string ParticipationState { get; set; } = "active";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class ExternalIdentity : IAuditedRecord
{
    public Guid Id { get; set; }
    public required string Source { get; set; }
    public required string EntityType { get; set; }
    public required string ExternalId { get; set; }
    public Guid CanonicalId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class Match : IAuditedRecord
{
    public Guid Id { get; set; }
    public Guid SeasonId { get; set; }
    public Guid HomeTeamId { get; set; }
    public Guid AwayTeamId { get; set; }
    public DateTime KickoffUtc { get; set; }
    public required string Status { get; set; }
    public string? Round { get; set; }
    public int? HomeScore { get; set; }
    public int? AwayScore { get; set; }
    public required Team HomeTeam { get; set; }
    public required Team AwayTeam { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public static class MatchRules
{
    public static bool IsValid(Guid homeTeamId, Guid awayTeamId, string status, int? homeScore, int? awayScore) =>
        homeTeamId != awayTeamId &&
        (((status is MatchStatus.Scheduled or MatchStatus.Postponed or MatchStatus.Cancelled) &&
          homeScore is null && awayScore is null) ||
         (status == MatchStatus.Finished && homeScore >= 0 && awayScore >= 0));
}

public static class SeasonRules
{
    public static bool IsValidStatus(string status) =>
        status is SeasonStatus.Upcoming or SeasonStatus.Active or SeasonStatus.Completed;
}
