using System.Globalization;
using System.Text;
using FormationFootball.Application;
using Microsoft.EntityFrameworkCore;

namespace FormationFootball.Infrastructure;

public sealed class FootballQueries(FootballDbContext db) : IFootballQueries
{
    public async Task<IReadOnlyList<CompetitionDto>> Competitions(CancellationToken ct) =>
        await db.Competitions.AsNoTracking().OrderBy(x => x.Name).ThenBy(x => x.Id)
            .Select(x => new CompetitionDto(x.Id, x.Name, x.CountryCode)).Take(100).ToListAsync(ct);

    public async Task<IReadOnlyList<SeasonDto>> Seasons(Guid? competitionId, string? status, CancellationToken ct) =>
        await db.Seasons.AsNoTracking()
            .Where(x => competitionId == null || x.CompetitionId == competitionId)
            .Where(x => status == null || x.Status == status)
            .OrderByDescending(x => x.StartDate).ThenBy(x => x.Id)
            .Select(x => new SeasonDto(x.Id, x.CompetitionId, x.Name, x.Status, x.StartDate, x.EndDate))
            .Take(100).ToListAsync(ct);

    public async Task<Page<MatchDto>> Matches(Guid? seasonId, string? cursor, int pageSize, CancellationToken ct)
    {
        var query = db.Matches.AsNoTracking().Where(x => seasonId == null || x.SeasonId == seasonId);
        if (cursor is not null)
        {
            var (kickoff, id) = MatchCursor.Decode(cursor);
            query = query.Where(x => x.KickoffUtc > kickoff || (x.KickoffUtc == kickoff && x.Id.CompareTo(id) > 0));
        }

        var rows = await query.OrderBy(x => x.KickoffUtc).ThenBy(x => x.Id).Take(pageSize + 1)
            .Select(x => new MatchDto(x.Id, x.SeasonId, x.KickoffUtc, x.Status,
                new TeamDto(x.HomeTeam.Id, x.HomeTeam.Name), new TeamDto(x.AwayTeam.Id, x.AwayTeam.Name),
                x.HomeScore == null ? null : new ScoreDto(x.HomeScore.Value, x.AwayScore!.Value)))
            .ToListAsync(ct);
        var hasMore = rows.Count > pageSize;
        if (hasMore) rows.RemoveAt(rows.Count - 1);
        return new Page<MatchDto>(rows, hasMore ? MatchCursor.Encode(rows[^1].KickoffUtc, rows[^1].Id) : null);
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
