namespace FormationFootball.Application;

/// <summary>A competition returned by the catalog endpoint.</summary>
public sealed record CompetitionDto(Guid Id, string Name, string CountryCode, string? Type, bool? IsActive);
/// <summary>A competition profile with a link to its seasons.</summary>
public sealed record CompetitionDetailDto(Guid Id, string Name, string CountryCode, string? Type, bool? IsActive, string SeasonsUrl);
/// <summary>A season belonging to a competition.</summary>
public sealed record SeasonDto(Guid Id, Guid CompetitionId, string Name, string Status, DateOnly StartDate, DateOnly EndDate);
/// <summary>A team and optional country code included in a match result.</summary>
public sealed record TeamDto(Guid Id, string Name, string? CountryCode);
/// <summary>A team returned by the team catalog endpoint.</summary>
public sealed record TeamCatalogDto(Guid Id, string Name, string? ShortName, string? CountryCode);
/// <summary>Detailed profile fields for a canonical team.</summary>
public sealed record TeamDetailDto(Guid Id, string Name, string? ShortName, string? CountryCode);
/// <summary>One historical team participation in an available source season.</summary>
public sealed record TeamSeasonDetailDto(Guid SeasonId, string SeasonName, Guid CompetitionId, string CompetitionName);
/// <summary>Historical team participation and recent matches from the available dataset.</summary>
public sealed record TeamHistoryDto(IReadOnlyList<TeamSeasonDetailDto> Seasons, IReadOnlyList<MatchDto> RecentMatches);
/// <summary>A player returned by the player catalog endpoint.</summary>
public sealed record PlayerCatalogDto(
    Guid Id, string DisplayName, string? FirstName, string? LastName, DateOnly? BirthDate, string? NationalityCode);
/// <summary>Detailed profile fields for a canonical player.</summary>
public sealed record PlayerDetailDto(
    Guid Id, string DisplayName, string? FirstName, string? LastName, DateOnly? BirthDate, string? NationalityCode);
/// <summary>Recorded goals and yellow cards from imported match highlights, not career totals.</summary>
public sealed record PlayerHighlightsDto(int Goals, int YellowCards, int MatchesWithHighlights);
/// <summary>The home and away score for a match.</summary>
public sealed record ScoreDto(int Home, int Away);
/// <summary>A match returned by the fixture endpoints.</summary>
public sealed record MatchDto(Guid Id, Guid SeasonId, DateTime? KickoffUtc, string Status, TeamDto Home, TeamDto Away, ScoreDto? Score,
    DateOnly? KickoffLocalDate = null, TimeOnly? KickoffLocalTime = null, string? Stage = null);
/// <summary>Matches grouped by their source stage, without inferring competition rules.</summary>
public sealed record SeasonStageDto(string Name, IReadOnlyList<MatchDto> Matches);
/// <summary>An available season and its source-provided stages and matches.</summary>
public sealed record SeasonOverviewDto(SeasonDto Season, CompetitionDto Competition, IReadOnlyList<SeasonStageDto> Stages);
/// <summary>An event recorded in a match timeline.</summary>
public sealed record MatchEventDto(
    Guid Id, Guid TeamId, Guid? PlayerId, string? PlayerName, int Minute, string Type, string? Detail);
/// <summary>Totals derived from one player's events in a match.</summary>
public sealed record PlayerMatchSummaryDto(
    Guid PlayerId, string PlayerName, Guid TeamId, int Goals, int YellowCards);
/// <summary>A match profile with an event timeline and derived player summaries.</summary>
public sealed record MatchDetailDto(
    Guid Id, Guid SeasonId, DateTime? KickoffUtc, string Status, TeamDto Home, TeamDto Away, ScoreDto? Score,
    IReadOnlyList<MatchEventDto> Events, IReadOnlyList<PlayerMatchSummaryDto> PlayerSummaries,
    DateOnly? KickoffLocalDate = null, TimeOnly? KickoffLocalTime = null, bool EventsAvailable = false);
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
    /// <summary>Returns the historical season overview, or null when the season does not exist.</summary>
    Task<SeasonOverviewDto?> SeasonOverview(Guid id, CancellationToken cancellationToken);
    /// <summary>Returns a cursor-paginated team catalog.</summary>
    Task<Page<TeamCatalogDto>> Teams(
        Guid? seasonId, Guid? competitionId, string? country, string? query, string? cursor, int pageSize, CancellationToken cancellationToken);
    /// <summary>Returns one team profile, or null when it does not exist.</summary>
    Task<TeamDetailDto?> Team(Guid id, CancellationToken cancellationToken);
    /// <summary>Returns available team history, or null when the team does not exist.</summary>
    Task<TeamHistoryDto?> TeamHistory(Guid id, CancellationToken cancellationToken);
    /// <summary>Returns a cursor-paginated player catalog.</summary>
    Task<Page<PlayerCatalogDto>> Players(string? query, string? cursor, int pageSize, CancellationToken cancellationToken);
    /// <summary>Returns one player profile, or null when it does not exist.</summary>
    Task<PlayerDetailDto?> Player(Guid id, CancellationToken cancellationToken);
    /// <summary>Returns recorded highlight totals, or null when the player does not exist.</summary>
    Task<PlayerHighlightsDto?> PlayerHighlights(Guid id, CancellationToken cancellationToken);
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
    /// <summary>Returns one match with its event timeline and derived player summaries.</summary>
    Task<MatchDetailDto?> MatchDetail(Guid id, CancellationToken cancellationToken);
    /// <summary>Returns the complete imported StatsBomb event array, or null when it has not been imported.</summary>
    Task<string?> StatsBombEvents(Guid matchId, CancellationToken cancellationToken);
}
