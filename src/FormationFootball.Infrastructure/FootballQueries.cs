using System.Globalization;
using System.Linq.Expressions;
using System.Text;
using System.Text.Json;
using FormationFootball.Application;
using FormationFootball.Domain;
using Microsoft.EntityFrameworkCore;

namespace FormationFootball.Infrastructure;

public sealed class FootballQueries(FootballDbContext db) : IFootballQueries
{
    private static readonly Expression<Func<Match, MatchDto>> MatchProjection = x =>
        new MatchDto(x.Id, x.SeasonId, x.KickoffUtc, x.Status,
            new TeamDto(x.HomeTeam.Id, x.HomeTeam.Name, x.HomeTeam.CountryCode), new TeamDto(x.AwayTeam.Id, x.AwayTeam.Name, x.AwayTeam.CountryCode),
            x.HomeScore == null ? null : new ScoreDto(x.HomeScore.Value, x.AwayScore!.Value),
            x.KickoffLocalDate, x.KickoffLocalTime, x.Round);

    public async Task<Page<CompetitionDto>> Competitions(
        string? country,
        string? type,
        bool? active,
        string? cursor,
        int pageSize,
        CancellationToken ct)
    {
        var query = db.Competitions.AsNoTracking()
            .Where(x => country == null || x.CountryCode == country)
            .Where(x => type == null || x.Type == type)
            .Where(x => active == null || x.IsActive == active);
        if (cursor is not null)
        {
            var (name, id) = CatalogCursor.DecodeCompetition(cursor);
            query = query.Where(x => x.Name.CompareTo(name) > 0 || (x.Name == name && x.Id.CompareTo(id) > 0));
        }

        var rows = await query.OrderBy(x => x.Name).ThenBy(x => x.Id).Take(pageSize + 1)
            .Select(x => new CompetitionDto(x.Id, x.Name, x.CountryCode, x.Type, x.IsActive)).ToListAsync(ct);
        var hasMore = rows.Count > pageSize;
        if (hasMore) rows.RemoveAt(rows.Count - 1);
        return new Page<CompetitionDto>(rows, hasMore ? CatalogCursor.EncodeCompetition(rows[^1].Name, rows[^1].Id) : null);
    }

    public Task<CompetitionDto?> Competition(Guid id, CancellationToken ct) =>
        db.Competitions.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new CompetitionDto(x.Id, x.Name, x.CountryCode, x.Type, x.IsActive))
            .SingleOrDefaultAsync(ct);

    public async Task<Page<SeasonDto>> Seasons(
        Guid? competitionId,
        string? status,
        string? cursor,
        int pageSize,
        CancellationToken ct)
    {
        var query = db.Seasons.AsNoTracking()
            .Where(x => competitionId == null || x.CompetitionId == competitionId)
            .Where(x => status == null || x.Status == status);
        if (cursor is not null)
        {
            var (startDate, id) = CatalogCursor.DecodeSeason(cursor);
            query = query.Where(x => x.StartDate < startDate || (x.StartDate == startDate && x.Id.CompareTo(id) > 0));
        }

        var rows = await query.OrderByDescending(x => x.StartDate).ThenBy(x => x.Id).Take(pageSize + 1)
            .Select(x => new SeasonDto(x.Id, x.CompetitionId, x.Name, x.Status, x.StartDate, x.EndDate))
            .ToListAsync(ct);
        var hasMore = rows.Count > pageSize;
        if (hasMore) rows.RemoveAt(rows.Count - 1);
        return new Page<SeasonDto>(
            rows,
            hasMore ? CatalogCursor.EncodeSeason(rows[^1].StartDate, rows[^1].Id) : null);
    }

    public async Task<Page<TeamCatalogDto>> Teams(
        Guid? seasonId,
        Guid? competitionId,
        string? country,
        string? search,
        string? cursor,
        int pageSize,
        CancellationToken ct)
    {
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim().ToLowerInvariant();
        var query = db.Teams.AsNoTracking()
            .Where(x => country == null || x.CountryCode == country)
            .Where(x => normalizedSearch == null || x.NormalizedName.Contains(normalizedSearch))
            .Where(x => seasonId == null ||
                db.TeamSeasons.Any(teamSeason => teamSeason.TeamId == x.Id && teamSeason.SeasonId == seasonId))
            .Where(x => competitionId == null ||
                db.TeamSeasons.Any(teamSeason =>
                    teamSeason.TeamId == x.Id &&
                    db.Seasons.Any(season =>
                        season.Id == teamSeason.SeasonId && season.CompetitionId == competitionId)));
        if (cursor is not null)
        {
            var (name, id) = CatalogCursor.DecodeTeam(cursor);
            query = query.Where(x => x.Name.CompareTo(name) > 0 || (x.Name == name && x.Id.CompareTo(id) > 0));
        }

        var rows = await query.OrderBy(x => x.Name).ThenBy(x => x.Id).Take(pageSize + 1)
            .Select(x => new TeamCatalogDto(x.Id, x.Name, x.ShortName, x.CountryCode))
            .ToListAsync(ct);
        var hasMore = rows.Count > pageSize;
        if (hasMore) rows.RemoveAt(rows.Count - 1);
        return new Page<TeamCatalogDto>(rows, hasMore ? CatalogCursor.EncodeTeam(rows[^1].Name, rows[^1].Id) : null);
    }

    public Task<TeamDetailDto?> Team(Guid id, CancellationToken ct) =>
        db.Teams.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new TeamDetailDto(x.Id, x.Name, x.ShortName, x.CountryCode))
            .SingleOrDefaultAsync(ct);

    public async Task<SeasonOverviewDto?> SeasonOverview(Guid id, CancellationToken ct)
    {
        var season = await (from s in db.Seasons.AsNoTracking()
                            join c in db.Competitions.AsNoTracking() on s.CompetitionId equals c.Id
                            where s.Id == id
                            select new
                            {
                                Season = new SeasonDto(s.Id, s.CompetitionId, s.Name, s.Status, s.StartDate, s.EndDate),
                                Competition = new CompetitionDto(c.Id, c.Name, c.CountryCode, c.Type, c.IsActive)
                            }).SingleOrDefaultAsync(ct);
        if (season is null) return null;
        var matches = await db.Matches.AsNoTracking().Where(x => x.SeasonId == id)
            .OrderBy(x => x.KickoffSortUtc).ThenBy(x => x.Id).Select(MatchProjection).ToListAsync(ct);
        var stages = matches.GroupBy(x => string.IsNullOrWhiteSpace(x.Stage) ? "Stage unavailable" : x.Stage)
            .Select(g => new SeasonStageDto(g.Key!, g.ToList())).ToList();
        return new SeasonOverviewDto(season.Season, season.Competition, stages);
    }

    public async Task<TeamHistoryDto?> TeamHistory(Guid id, CancellationToken ct)
    {
        if (!await db.Teams.AsNoTracking().AnyAsync(x => x.Id == id, ct)) return null;
        var seasons = await (from ts in db.TeamSeasons.AsNoTracking()
                             join s in db.Seasons.AsNoTracking() on ts.SeasonId equals s.Id
                             join c in db.Competitions.AsNoTracking() on s.CompetitionId equals c.Id
                             where ts.TeamId == id
                             orderby s.StartDate descending, c.Name
                             select new TeamSeasonDetailDto(s.Id, s.Name, c.Id, c.Name)).ToListAsync(ct);
        var matches = await db.Matches.AsNoTracking().Where(x => x.HomeTeamId == id || x.AwayTeamId == id)
            .OrderByDescending(x => x.KickoffSortUtc).ThenBy(x => x.Id).Take(10)
            .Select(MatchProjection).ToListAsync(ct);
        return new TeamHistoryDto(seasons, matches);
    }

    public async Task<Page<PlayerCatalogDto>> Players(
        string? search,
        string? cursor,
        int pageSize,
        CancellationToken ct)
    {
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim().ToLowerInvariant();
        var query = db.Players.AsNoTracking()
            .Where(x => normalizedSearch == null || x.NormalizedDisplayName.Contains(normalizedSearch));
        if (cursor is not null)
        {
            var (displayName, id) = CatalogCursor.DecodePlayer(cursor);
            query = query.Where(x =>
                x.DisplayName.CompareTo(displayName) > 0 ||
                (x.DisplayName == displayName && x.Id.CompareTo(id) > 0));
        }

        var rows = await query.OrderBy(x => x.DisplayName).ThenBy(x => x.Id).Take(pageSize + 1)
            .Select(x => new PlayerCatalogDto(
                x.Id, x.DisplayName, x.FirstName, x.LastName, x.BirthDate, x.NationalityCode))
            .ToListAsync(ct);
        var hasMore = rows.Count > pageSize;
        if (hasMore) rows.RemoveAt(rows.Count - 1);
        return new Page<PlayerCatalogDto>(
            rows,
            hasMore ? CatalogCursor.EncodePlayer(rows[^1].DisplayName, rows[^1].Id) : null);
    }

    public Task<PlayerDetailDto?> Player(Guid id, CancellationToken ct) =>
        db.Players.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new PlayerDetailDto(
                x.Id, x.DisplayName, x.FirstName, x.LastName, x.BirthDate, x.NationalityCode))
            .SingleOrDefaultAsync(ct);

    public async Task<PlayerHighlightsDto?> PlayerHighlights(Guid id, CancellationToken ct)
    {
        if (!await db.Players.AsNoTracking().AnyAsync(x => x.Id == id, ct)) return null;
        var events = db.MatchEvents.AsNoTracking().Where(x => x.PlayerId == id);
        var goals = await events.CountAsync(x => x.Type == MatchEventType.Goal, ct);
        var yellowCards = await events.CountAsync(x => x.Type == MatchEventType.YellowCard, ct);
        var matches = await events.Select(x => x.MatchId).Distinct().CountAsync(ct);
        return new PlayerHighlightsDto(goals, yellowCards, matches);
    }

    public async Task<Page<MatchDto>> Matches(
        Guid? seasonId,
        Guid? teamId,
        string? status,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? cursor,
        int pageSize,
        CancellationToken ct)
    {
        var query = db.Matches.AsNoTracking()
            .Where(x => seasonId == null || x.SeasonId == seasonId)
            .Where(x => teamId == null || x.HomeTeamId == teamId || x.AwayTeamId == teamId)
            .Where(x => status == null || x.Status == status)
            .Where(x => fromUtc == null || x.KickoffUtc >= fromUtc)
            .Where(x => toUtc == null || x.KickoffUtc < toUtc);
        if (cursor is not null)
        {
            var (kickoff, id) = MatchCursor.Decode(cursor);
            query = query.Where(x => x.KickoffSortUtc > kickoff || (x.KickoffSortUtc == kickoff && x.Id.CompareTo(id) > 0));
        }

        var rows = await query.OrderBy(x => x.KickoffSortUtc).ThenBy(x => x.Id).Take(pageSize + 1)
            .Select(x => new
            {
                Match = new MatchDto(x.Id, x.SeasonId, x.KickoffUtc, x.Status,
                    new TeamDto(x.HomeTeam.Id, x.HomeTeam.Name, x.HomeTeam.CountryCode),
                    new TeamDto(x.AwayTeam.Id, x.AwayTeam.Name, x.AwayTeam.CountryCode),
                    x.HomeScore == null ? null : new ScoreDto(x.HomeScore.Value, x.AwayScore!.Value),
                    x.KickoffLocalDate, x.KickoffLocalTime, x.Round),
                x.KickoffSortUtc
            })
            .ToListAsync(ct);
        var hasMore = rows.Count > pageSize;
        if (hasMore) rows.RemoveAt(rows.Count - 1);
        return new Page<MatchDto>(rows.Select(x => x.Match).ToList(),
            hasMore ? MatchCursor.Encode(rows[^1].KickoffSortUtc, rows[^1].Match.Id) : null);
    }

    public Task<MatchDto?> Match(Guid id, CancellationToken ct) =>
        db.Matches.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(MatchProjection)
            .SingleOrDefaultAsync(ct);

    public async Task<MatchDetailDto?> MatchDetail(Guid id, CancellationToken ct)
    {
        var match = await db.Matches.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new MatchDetailDto(
                x.Id,
                x.SeasonId,
                x.KickoffUtc,
                x.Status,
                new TeamDto(x.HomeTeam.Id, x.HomeTeam.Name, x.HomeTeam.CountryCode),
                new TeamDto(x.AwayTeam.Id, x.AwayTeam.Name, x.AwayTeam.CountryCode),
                x.HomeScore == null ? null : new ScoreDto(x.HomeScore.Value, x.AwayScore!.Value),
                Array.Empty<MatchEventDto>(),
                Array.Empty<PlayerMatchSummaryDto>(),
                x.KickoffLocalDate, x.KickoffLocalTime,
                db.StatsBombMatchData.Any(data => data.MatchId == x.Id)))
            .SingleOrDefaultAsync(ct);
        if (match is null) return null;

        var events = await (
            from matchEvent in db.MatchEvents.AsNoTracking()
            join player in db.Players.AsNoTracking()
                on matchEvent.PlayerId equals player.Id into playerRows
            from player in playerRows.DefaultIfEmpty()
            where matchEvent.MatchId == id
            orderby matchEvent.Minute, matchEvent.Id
            select new
            {
                matchEvent.Id,
                matchEvent.TeamId,
                matchEvent.PlayerId,
                PlayerName = player == null ? null : player.DisplayName,
                matchEvent.Minute,
                matchEvent.Type,
                matchEvent.Detail
            }).ToListAsync(ct);

        var eventDtos = events.Select(x => new MatchEventDto(
            x.Id, x.TeamId, x.PlayerId, x.PlayerName, x.Minute, x.Type, x.Detail)).ToList();

        var playerSummaries = events
            .Where(x => x.PlayerId.HasValue)
            .GroupBy(x => new { PlayerId = x.PlayerId!.Value, x.PlayerName, x.TeamId })
            .Select(group => new PlayerMatchSummaryDto(
                group.Key.PlayerId,
                group.Key.PlayerName ?? "Unknown player",
                group.Key.TeamId,
                group.Count(x => x.Type == MatchEventType.Goal),
                group.Count(x => x.Type == MatchEventType.YellowCard)))
            .OrderByDescending(x => x.Goals)
            .ThenBy(x => x.PlayerName)
            .ToList();

        return match with { Events = eventDtos, PlayerSummaries = playerSummaries };
    }

    public Task<string?> StatsBombEvents(Guid matchId, CancellationToken ct) =>
        db.StatsBombMatchData.AsNoTracking().Where(x => x.MatchId == matchId)
            .Select(x => x.EventsJson).SingleOrDefaultAsync(ct);
}

public static class CatalogCursor
{
    private sealed record Payload(string Kind, string? Value, Guid Id);

    public static string EncodeCompetition(string name, Guid id) =>
        Encode(new Payload("competition", name, id));

    public static (string Name, Guid Id) DecodeCompetition(string cursor)
    {
        var payload = Decode(cursor, "competition");
        return (payload.Value!, payload.Id);
    }

    public static string EncodeTeam(string name, Guid id) =>
        Encode(new Payload("team", name, id));

    public static (string Name, Guid Id) DecodeTeam(string cursor)
    {
        var payload = Decode(cursor, "team");
        return (payload.Value!, payload.Id);
    }

    public static string EncodePlayer(string displayName, Guid id) =>
        Encode(new Payload("player", displayName, id));

    public static (string DisplayName, Guid Id) DecodePlayer(string cursor)
    {
        var payload = Decode(cursor, "player");
        return (payload.Value!, payload.Id);
    }

    public static string EncodeSeason(DateOnly startDate, Guid id) =>
        Encode(new Payload("season", startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), id));

    public static (DateOnly StartDate, Guid Id) DecodeSeason(string cursor)
    {
        var payload = Decode(cursor, "season");
        if (DateOnly.TryParseExact(payload.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var startDate))
            return (startDate, payload.Id);
        throw new ArgumentException("Invalid season cursor.", nameof(cursor));
    }

    private static string Encode(Payload payload) =>
        Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(payload));

    private static Payload Decode(string cursor, string expectedKind)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<Payload>(Convert.FromBase64String(cursor));
            if (payload is not null && payload.Kind == expectedKind && payload.Value is not null)
                return payload;
        }
        catch (FormatException) { }
        catch (JsonException) { }
        throw new ArgumentException($"Invalid {expectedKind} cursor.", nameof(cursor));
    }
}

public static class MatchCursor
{
    public static string Encode(DateTime kickoff, Guid id) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes($"{kickoff.ToUniversalTime():O}|{id:D}"));

    public static (DateTime Kickoff, Guid Id) Decode(string cursor)
    {
        try
        {
            var parts = Encoding.UTF8.GetString(Convert.FromBase64String(cursor)).Split('|');
            if (parts.Length == 2 &&
                DateTime.TryParseExact(parts[0], "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var kickoff) &&
                kickoff.Kind == DateTimeKind.Utc && Guid.TryParseExact(parts[1], "D", out var id))
                return (kickoff, id);
        }
        catch (FormatException) { }
        throw new ArgumentException("Invalid match cursor.", nameof(cursor));
    }
}
