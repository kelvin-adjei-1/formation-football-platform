namespace FormationFootball.Application;

public sealed record CompetitionDto(Guid Id, string Name, string CountryCode);
public sealed record SeasonDto(Guid Id, Guid CompetitionId, string Name, string Status, DateOnly StartDate, DateOnly EndDate);
public sealed record TeamDto(Guid Id, string Name);
public sealed record ScoreDto(int Home, int Away);
public sealed record MatchDto(Guid Id, Guid SeasonId, DateTime KickoffUtc, string Status, TeamDto Home, TeamDto Away, ScoreDto? Score);
public sealed record Page<T>(IReadOnlyList<T> Items, string? NextCursor);

public interface IFootballQueries
{
    Task<IReadOnlyList<CompetitionDto>> Competitions(CancellationToken cancellationToken);
    Task<IReadOnlyList<SeasonDto>> Seasons(Guid? competitionId, string? status, CancellationToken cancellationToken);
    Task<Page<MatchDto>> Matches(Guid? seasonId, string? cursor, int pageSize, CancellationToken cancellationToken);
}
