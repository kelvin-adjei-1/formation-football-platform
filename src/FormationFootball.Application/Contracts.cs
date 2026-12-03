namespace FormationFootball.Application;

public sealed record CompetitionDto(Guid Id, string Name, string CountryCode, string? Type, bool IsActive);
public sealed record CompetitionDetailDto(Guid Id, string Name, string CountryCode, string? Type, bool IsActive, string SeasonsUrl);
public sealed record SeasonDto(Guid Id, Guid CompetitionId, string Name, string Status, DateOnly StartDate, DateOnly EndDate);
public sealed record TeamDto(Guid Id, string Name);
public sealed record TeamCatalogDto(Guid Id, string Name, string? ShortName, string? CountryCode);
public sealed record PlayerCatalogDto(
    Guid Id, string DisplayName, string? FirstName, string? LastName, DateOnly? BirthDate, string? NationalityCode);
public sealed record ScoreDto(int Home, int Away);
public sealed record MatchDto(Guid Id, Guid SeasonId, DateTime KickoffUtc, string Status, TeamDto Home, TeamDto Away, ScoreDto? Score);
public sealed record Page<T>(IReadOnlyList<T> Items, string? NextCursor);

public interface IFootballQueries
{
    Task<Page<CompetitionDto>> Competitions(
        string? country, string? type, bool? active, string? cursor, int pageSize, CancellationToken cancellationToken);
    Task<CompetitionDto?> Competition(Guid id, CancellationToken cancellationToken);
    Task<Page<SeasonDto>> Seasons(Guid? competitionId, string? status, string? cursor, int pageSize, CancellationToken cancellationToken);
    Task<Page<TeamCatalogDto>> Teams(
        Guid? seasonId, Guid? competitionId, string? country, string? query, string? cursor, int pageSize, CancellationToken cancellationToken);
    Task<Page<PlayerCatalogDto>> Players(string? query, string? cursor, int pageSize, CancellationToken cancellationToken);
    Task<Page<MatchDto>> Matches(
        Guid? seasonId,
        Guid? teamId,
        string? status,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken);
    Task<MatchDto?> Match(Guid id, CancellationToken cancellationToken);
}
