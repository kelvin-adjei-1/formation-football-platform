namespace FormationFootball.Application;

/// <summary>A competition returned by the catalog endpoint.</summary>
public sealed record CompetitionDto(Guid Id, string Name, string CountryCode, string? Type, bool IsActive);
/// <summary>A competition profile with a link to its seasons.</summary>
public sealed record CompetitionDetailDto(Guid Id, string Name, string CountryCode, string? Type, bool IsActive, string SeasonsUrl);
/// <summary>A season belonging to a competition.</summary>
public sealed record SeasonDto(Guid Id, Guid CompetitionId, string Name, string Status, DateOnly StartDate, DateOnly EndDate);
/// <summary>A team name included in a match result.</summary>
public sealed record TeamDto(Guid Id, string Name);
/// <summary>A team returned by the team catalog endpoint.</summary>
public sealed record TeamCatalogDto(Guid Id, string Name, string? ShortName, string? CountryCode);
/// <summary>Detailed profile fields for a canonical team.</summary>
public sealed record TeamDetailDto(Guid Id, string Name, string? ShortName, string? CountryCode);
/// <summary>A player returned by the player catalog endpoint.</summary>
public sealed record PlayerCatalogDto(
    Guid Id, string DisplayName, string? FirstName, string? LastName, DateOnly? BirthDate, string? NationalityCode);
/// <summary>Detailed profile fields for a canonical player.</summary>
public sealed record PlayerDetailDto(
    Guid Id, string DisplayName, string? FirstName, string? LastName, DateOnly? BirthDate, string? NationalityCode);
/// <summary>The home and away score for a match.</summary>
public sealed record ScoreDto(int Home, int Away);
/// <summary>A match returned by the fixture endpoints.</summary>
public sealed record MatchDto(Guid Id, Guid SeasonId, DateTime KickoffUtc, string Status, TeamDto Home, TeamDto Away, ScoreDto? Score);
/// <summary>A cursor-paginated response page.</summary>
public sealed record Page<T>(IReadOnlyList<T> Items, string? NextCursor);

/// <summary>Provides read-only queries for football catalog and match data.</summary>
public interface IFootballQueries
{
    /// <summary>Returns a cursor-paginated competition catalog.</summary>
    Task<Page<CompetitionDto>> Competitions(
        string? country, string? type, bool? active, string? cursor, int pageSize, CancellationToken cancellationToken);
    /// <summary>Returns one competition, or null when it does not exist.</summary>
    Task<CompetitionDto?> Competition(Guid id, CancellationToken cancellationToken);
    /// <summary>Returns a cursor-paginated season catalog.</summary>
    Task<Page<SeasonDto>> Seasons(Guid? competitionId, string? status, string? cursor, int pageSize, CancellationToken cancellationToken);
    /// <summary>Returns a cursor-paginated team catalog.</summary>
    Task<Page<TeamCatalogDto>> Teams(
        Guid? seasonId, Guid? competitionId, string? country, string? query, string? cursor, int pageSize, CancellationToken cancellationToken);
    /// <summary>Returns one team profile, or null when it does not exist.</summary>
    Task<TeamDetailDto?> Team(Guid id, CancellationToken cancellationToken);
    /// <summary>Returns a cursor-paginated player catalog.</summary>
    Task<Page<PlayerCatalogDto>> Players(string? query, string? cursor, int pageSize, CancellationToken cancellationToken);
    /// <summary>Returns one player profile, or null when it does not exist.</summary>
    Task<PlayerDetailDto?> Player(Guid id, CancellationToken cancellationToken);
    /// <summary>Returns a cursor-paginated match catalog.</summary>
    Task<Page<MatchDto>> Matches(
        Guid? seasonId,
        Guid? teamId,
        string? status,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken);
    /// <summary>Returns one match, or null when it does not exist.</summary>
    Task<MatchDto?> Match(Guid id, CancellationToken cancellationToken);
}
