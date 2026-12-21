using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FormationFootball.Domain;
using FormationFootball.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FormationFootball.Ingestion.Worker;

public sealed class StatsBombOpenDataImporter(FootballDbContext db, HttpClient http)
{
    private const string Source = "statsbomb-open-data";
    private const string MappingVersion = "1";
    private static readonly IReadOnlyDictionary<string, string> CountryCodes = BuildCountryCodes();
    private static readonly Guid[] LegacyDemoIds =
    [
        Guid.Parse("10000000-0000-0000-0000-000000000001"),
        Guid.Parse("20000000-0000-0000-0000-000000000001"),
        Guid.Parse("30000000-0000-0000-0000-000000000001"),
        Guid.Parse("30000000-0000-0000-0000-000000000002"),
        Guid.Parse("40000000-0000-0000-0000-000000000001"),
        Guid.Parse("50000000-0000-0000-0000-000000000001"),
        Guid.Parse("50000000-0000-0000-0000-000000000002"),
        Guid.Parse("50000000-0000-0000-0000-000000000003")
    ];

    public async Task<ImportResult> ImportAllAsync(bool refreshEvents, int? maxMatches, CancellationToken cancellationToken, bool dryRun = false)
    {
        if (maxMatches.HasValue && maxMatches.Value < 0)
            throw new ArgumentOutOfRangeException(nameof(maxMatches), "The match limit cannot be negative.");
        if (dryRun && !maxMatches.HasValue)
            throw new ArgumentException("Dry-run requires a maximum match count.", nameof(maxMatches));
        if (dryRun && refreshEvents)
            throw new ArgumentException("Refresh-events cannot be combined with dry-run.", nameof(refreshEvents));

        const string competitionsPath = "data/competitions.json";
        var competitionsJson = await DownloadAsync(competitionsPath, cancellationToken);
        var seasons = ParseSourceArray(competitionsJson, "competition-catalogue", competitionsPath, null);
        var matchesToImport = new List<MatchSource>();
        foreach (var competition in seasons)
        {
            var competitionKey = GetCompetitionRecordId(competition);
            var (competitionId, seasonId) = ValidateSourceData(
                "competition-catalogue",
                [competitionsPath],
                competitionKey,
                () => (GetInt32(competition, "competition_id"), GetInt32(competition, "season_id")));
            var competitionName = ValidateSourceData(
                "competition-catalogue",
                [competitionsPath],
                competitionKey,
                () =>
                {
                    var name = GetRequiredString(competition, "competition_name");
                    var seasonName = GetRequiredString(competition, "season_name");
                    _ = GetString(competition, "country_name");
                    _ = GetString(competition, "competition_gender");
                    return $"{name} / {seasonName}";
                });
            var seasonKey = $"{competitionId}:{seasonId}";
            var matchesPath = $"data/matches/{competitionId}/{seasonId}.json";
            var matchesJson = await DownloadAsync(matchesPath, cancellationToken);
            var sourceMatches = ParseSourceArray(matchesJson, "match-catalogue", matchesPath, seasonKey);
            if (sourceMatches.Length == 0)
                throw new ImportDataRejectedException(
                    "match-catalogue",
                    [matchesPath],
                    seasonKey,
                    new InvalidDataException($"StatsBomb season {seasonKey} has no matches; its date range is unavailable."));

            foreach (var sourceMatch in sourceMatches)
            {
                var matchSource = ValidateSourceData(
                    "match-catalogue",
                    [matchesPath],
                    GetSourceRecordId(sourceMatch, "match_id"),
                    () => new MatchSource(
                        GetInt32(sourceMatch, "match_id"),
                        GetRequiredString(sourceMatch, "last_updated"),
                        GetInt32(sourceMatch.GetProperty("home_team"), "home_team_id"),
                        GetInt32(sourceMatch.GetProperty("away_team"), "away_team_id"),
                        GetString(sourceMatch, "metadata", "data_version")));
                matchesToImport.Add(matchSource);
            }
            await ImportSeasonAsync(competition, sourceMatches, matchesPath, seasonKey, dryRun, cancellationToken);
            var prefix = dryRun ? "Dry run catalogue" : "Catalogue";
            var suffix = dryRun ? " (not written)." : ".";
            Console.WriteLine($"{prefix}: {competitionName} ({sourceMatches.Length} matches){suffix}");
        }

        var imported = 0;
        var validated = 0;
        var skipped = 0;
        var processed = 0;
        foreach (var source in matchesToImport)
        {
            if (maxMatches.HasValue && processed >= maxMatches.Value) break;
            if (!dryRun)
            {
                var id = StableId("match", source.Id.ToString(CultureInfo.InvariantCulture));
                var existingVersion = await db.StatsBombMatchData.AsNoTracking()
                    .Where(x => x.MatchId == id).Select(x => x.SourceVersion).SingleOrDefaultAsync(cancellationToken);
                if (!refreshEvents && existingVersion == $"{source.Version}|{MappingVersion}")
                {
                    skipped++;
                    continue;
                }
            }

            var lineupJson = await DownloadAsync($"data/lineups/{source.Id}.json", cancellationToken);
            var eventsJson = await DownloadAsync($"data/events/{source.Id}.json", cancellationToken);
            await ImportMatchDataAsync(source, lineupJson, eventsJson, DateTimeOffset.UtcNow, dryRun, cancellationToken);
            processed++;
            if (dryRun)
                validated++;
            else
                imported++;
            Console.WriteLine(dryRun
                ? $"Dry run match data: validated {validated}/{matchesToImport.Count} event/lineup pairs."
                : $"Match data: {imported + skipped}/{matchesToImport.Count}; imported {imported}, already current {skipped}.");
        }
        return new ImportResult(seasons.Length, matchesToImport.Count, imported, skipped, validated);
    }

    private async Task ImportSeasonAsync(
        JsonElement competition,
        JsonElement[] sourceMatches,
        string sourcePath,
        string seasonKey,
        bool dryRun,
        CancellationToken ct)
    {
        var competitionExternalId = GetInt32(competition, "competition_id").ToString(CultureInfo.InvariantCulture);
        var seasonNumber = GetInt32(competition, "season_id").ToString(CultureInfo.InvariantCulture);
        var seasonExternalId = $"{competitionExternalId}:{seasonNumber}";
        var competitionId = StableId("competition", competitionExternalId);
        // Preserve the original sample's public season ID.
        var seasonId = StableId("season", seasonExternalId == "43:3" ? "3" : seasonExternalId);
        var dates = new List<DateOnly>(sourceMatches.Length);
        var teams = new Dictionary<int, Team>();
        var matches = new List<Match>(sourceMatches.Length);
        var participationKeys = new HashSet<(Guid TeamId, Guid SeasonId)>();

        foreach (var source in sourceMatches)
        {
            var matchId = GetSourceRecordId(source, "match_id");
            var date = ValidateSourceData(
                "match-metadata",
                [sourcePath],
                matchId,
                () =>
                {
                    var home = GetTeam(source, "home_team", "home_team_id", "home_team_name", teams);
                    var away = GetTeam(source, "away_team", "away_team_id", "away_team_name", teams);
                    if (home.Id == away.Id)
                        throw new InvalidDataException($"Match {GetInt32(source, "match_id")} lists the same team for both sides.");
                    var homeScore = GetNullableInt32(source, "home_score");
                    var awayScore = GetNullableInt32(source, "away_score");
                    if (!homeScore.HasValue || !awayScore.HasValue)
                        throw new InvalidDataException($"Match {GetInt32(source, "match_id")} has no completed score.");
                    if (homeScore.Value < 0 || awayScore.Value < 0)
                        throw new InvalidDataException($"Match {GetInt32(source, "match_id")} has a negative score.");
                    var matchDate = DateOnly.Parse(GetRequiredString(source, "match_date"), CultureInfo.InvariantCulture);
                    var time = GetString(source, "kick_off");
                    participationKeys.Add((home.Id, seasonId));
                    participationKeys.Add((away.Id, seasonId));
                    matches.Add(new Match
                    {
                        Id = StableId("match", GetInt32(source, "match_id").ToString(CultureInfo.InvariantCulture)),
                        SeasonId = seasonId,
                        HomeTeamId = home.Id,
                        AwayTeamId = away.Id,
                        HomeTeam = home,
                        AwayTeam = away,
                        KickoffLocalDate = matchDate,
                        KickoffLocalTime = time is null ? null : TimeOnly.Parse(time, CultureInfo.InvariantCulture),
                        Status = MatchStatus.Finished,
                        Round = GetString(source, "competition_stage", "name"),
                        HomeScore = homeScore,
                        AwayScore = awayScore
                    });
                    return matchDate;
                });
            dates.Add(date);
        }

        if (dryRun) return;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await RemoveLegacyDemoDataAsync(ct);
        UpsertCompetition(new Competition
        {
            Id = competitionId,
            Name = GetRequiredString(competition, "competition_name"),
            CountryCode = CountryCode(GetString(competition, "country_name")) ?? "ZZ",
            Type = competition.TryGetProperty("competition_international", out var international) &&
                   international.ValueKind == JsonValueKind.True ? "international" : null,
            Gender = GetString(competition, "competition_gender"),
            IsActive = null
        });
        UpsertSeason(new Season
        {
            Id = seasonId, CompetitionId = competitionId, Name = GetRequiredString(competition, "season_name"),
            StartDate = dates.Min(), EndDate = dates.Max(), Status = SeasonStatus.Unknown
        });
        UpsertTeams(teams);
        UpsertMatches(matches);
        await UpsertParticipationsAsync(participationKeys, seasonId, ct);
        await UpsertIdentitiesAsync(competitionExternalId, competitionId, seasonExternalId, seasonId, teams, sourceMatches, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        db.ChangeTracker.Clear();
    }

    private async Task ImportMatchDataAsync(MatchSource source, string lineupJson, string eventsJson, DateTimeOffset retrievedAtUtc, bool dryRun, CancellationToken ct)
    {
        var matchId = StableId("match", source.Id.ToString(CultureInfo.InvariantCulture));
        var parsed = ValidateSourceData(
            "match-data",
            [$"data/lineups/{source.Id}.json", $"data/events/{source.Id}.json"],
            source.Id.ToString(CultureInfo.InvariantCulture),
            () => ParseMatchData(source, lineupJson, eventsJson, matchId));
        if (dryRun) return;

        var players = parsed.Players;
        var events = parsed.Events;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        UpsertPlayers(players);
        await UpsertPlayerIdentitiesAsync(players, ct);
        await db.MatchEvents.Where(x => x.MatchId == matchId).ExecuteDeleteAsync(ct);
        db.MatchEvents.AddRange(events);
        var raw = await db.StatsBombMatchData.FindAsync([matchId], ct);
        if (raw is null)
            db.StatsBombMatchData.Add(new StatsBombMatchData
                { MatchId = matchId, SourceVersion = $"{source.Version}|{MappingVersion}", DataVersion = source.DataVersion,
                    RetrievedAtUtc = retrievedAtUtc, EventsJson = eventsJson, LineupJson = lineupJson });
        else
        {
            raw.SourceVersion = $"{source.Version}|{MappingVersion}";
            raw.DataVersion = source.DataVersion;
            raw.RetrievedAtUtc = retrievedAtUtc;
            raw.EventsJson = eventsJson;
            raw.LineupJson = lineupJson;
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        db.ChangeTracker.Clear();
    }

    private static ParsedMatchData ParseMatchData(MatchSource source, string lineupJson, string eventsJson, Guid matchId)
    {
        var players = new Dictionary<int, Player>();
        var events = new List<MatchEvent>();
        var eventIds = new HashSet<Guid>();
        using var lineupDocument = JsonDocument.Parse(lineupJson);
        foreach (var team in lineupDocument.RootElement.EnumerateArray())
        {
            if (!TryGetArray(team, "lineup", out var lineup)) continue;
            foreach (var player in lineup.EnumerateArray())
                AddLineupPlayer(player, players);
        }
        using var eventsDocument = JsonDocument.Parse(eventsJson);
        foreach (var sourceEvent in eventsDocument.RootElement.EnumerateArray())
        {
            AddEventPlayer(sourceEvent, "player", players);
            AddStartingPlayers(sourceEvent, players);
            AddSubstitutePlayer(sourceEvent, players);
            if (!StatsBombEventMapper.TryMap(sourceEvent, out var type, out var detail))
                continue;
            if (!TryGetObject(sourceEvent, "team", out var eventTeam))
                throw new InvalidDataException($"Match {source.Id} contains a mapped event without a team.");
            var teamId = GetInt32(eventTeam, "id");
            if (teamId != source.HomeTeamId && teamId != source.AwayTeamId)
                throw new InvalidDataException($"Match {source.Id} contains a mapped event for a non-participant team.");
            var minute = GetInt32(sourceEvent, "minute");
            if (minute < 0) throw new InvalidDataException($"Match {source.Id} contains a negative event minute.");
            Guid? playerId = TryGetObject(sourceEvent, "player", out var eventPlayer)
                ? StableId("player", GetInt32(eventPlayer, "id").ToString(CultureInfo.InvariantCulture)) : null;
            var eventId = Guid.Parse(GetRequiredString(sourceEvent, "id"));
            if (!eventIds.Add(eventId))
                throw new InvalidDataException($"Match {source.Id} contains duplicate mapped event ID '{eventId}'.");
            events.Add(new MatchEvent
            {
                Id = eventId, MatchId = matchId,
                TeamId = StableId("team", teamId.ToString(CultureInfo.InvariantCulture)),
                PlayerId = playerId, Minute = minute, Type = type, Detail = detail
            });
        }
        return new ParsedMatchData(players, events);
    }

    private async Task RemoveLegacyDemoDataAsync(CancellationToken cancellationToken)
    {
        var competitionId = LegacyDemoIds[0];
        var seasonId = LegacyDemoIds[1];
        var homeId = LegacyDemoIds[2];
        var awayId = LegacyDemoIds[3];
        var matchId = LegacyDemoIds[4];
        var playerId = LegacyDemoIds[5];
        var secondPlayerId = LegacyDemoIds[6];
        var thirdPlayerId = LegacyDemoIds[7];
        var demoIdentities = await db.ExternalIdentities
            .Where(identity =>
                identity.Source == "demo" &&
                LegacyDemoIds.Contains(identity.CanonicalId))
            .ToListAsync(cancellationToken);
        db.ExternalIdentities.RemoveRange(demoIdentities);
        db.MatchEvents.RemoveRange(await db.MatchEvents
            .Where(matchEvent => matchEvent.MatchId == matchId)
            .ToListAsync(cancellationToken));
        var demoMatch = await db.Matches.FindAsync([matchId], cancellationToken);
        if (demoMatch is not null) db.Matches.Remove(demoMatch);
        db.TeamSeasons.RemoveRange(await db.TeamSeasons
            .Where(participation =>
                participation.SeasonId == seasonId &&
                new[] { homeId, awayId }.Contains(participation.TeamId))
            .ToListAsync(cancellationToken));
        db.Teams.RemoveRange(await db.Teams
            .Where(team => team.Id == homeId || team.Id == awayId)
            .ToListAsync(cancellationToken));
        db.Players.RemoveRange(await db.Players
            .Where(player => player.Id == playerId || player.Id == secondPlayerId || player.Id == thirdPlayerId)
            .ToListAsync(cancellationToken));
        var demoSeason = await db.Seasons.FindAsync([seasonId], cancellationToken);
        if (demoSeason is not null) db.Seasons.Remove(demoSeason);
        var demoCompetition = await db.Competitions.FindAsync([competitionId], cancellationToken);
        if (demoCompetition is not null) db.Competitions.Remove(demoCompetition);
    }

    private void UpsertCompetition(Competition imported)
    {
        var existing = db.Competitions.Find(imported.Id);
        if (existing is null) db.Competitions.Add(imported);
        else
        {
            existing.Name = imported.Name;
            existing.CountryCode = imported.CountryCode;
            existing.Type = imported.Type;
            existing.Gender = imported.Gender;
            existing.IsActive = imported.IsActive;
        }
    }

    private void UpsertSeason(Season imported)
    {
        var existing = db.Seasons.Find(imported.Id);
        if (existing is null) db.Seasons.Add(imported);
        else
        {
            existing.CompetitionId = imported.CompetitionId;
            existing.Name = imported.Name;
            existing.StartDate = imported.StartDate;
            existing.EndDate = imported.EndDate;
            existing.Status = imported.Status;
        }
    }

    private void UpsertTeams(Dictionary<int, Team> importedTeams)
    {
        var ids = importedTeams.Keys
            .Select(id => StableId("team", id.ToString(CultureInfo.InvariantCulture)))
            .ToArray();
        var existingTeams = db.Teams.Where(team => ids.Contains(team.Id)).ToDictionary(team => team.Id);
        foreach (var imported in importedTeams.Values)
        {
            if (!existingTeams.TryGetValue(imported.Id, out var existing))
                db.Teams.Add(imported);
            else
            {
                existing.Name = imported.Name;
                existing.ShortName = imported.ShortName;
                existing.CountryCode = imported.CountryCode;
            }
        }
    }

    private void UpsertPlayers(Dictionary<int, Player> importedPlayers)
    {
        var ids = importedPlayers.Keys
            .Select(id => StableId("player", id.ToString(CultureInfo.InvariantCulture)))
            .ToArray();
        var existingPlayers = db.Players.Where(player => ids.Contains(player.Id)).ToDictionary(player => player.Id);
        foreach (var imported in importedPlayers.Values)
        {
            if (!existingPlayers.TryGetValue(imported.Id, out var existing))
                db.Players.Add(imported);
            else
            {
                existing.DisplayName = imported.DisplayName;
                existing.FirstName = imported.FirstName ?? existing.FirstName;
                existing.LastName = imported.LastName ?? existing.LastName;
                existing.BirthDate = imported.BirthDate ?? existing.BirthDate;
                existing.NationalityCode = imported.NationalityCode ?? existing.NationalityCode;
            }
        }
    }

    private void UpsertMatches(IEnumerable<Match> importedMatches)
    {
        foreach (var imported in importedMatches)
        {
            var existing = db.Matches.Find(imported.Id);
            if (existing is null)
            {
                imported.HomeTeam = db.Teams.Local.Single(team => team.Id == imported.HomeTeamId);
                imported.AwayTeam = db.Teams.Local.Single(team => team.Id == imported.AwayTeamId);
                db.Matches.Add(imported);
            }
            else
            {
                existing.SeasonId = imported.SeasonId;
                existing.HomeTeamId = imported.HomeTeamId;
                existing.AwayTeamId = imported.AwayTeamId;
                if (existing.KickoffLocalDate.HasValue &&
                    (existing.KickoffLocalDate != imported.KickoffLocalDate || existing.KickoffLocalTime != imported.KickoffLocalTime))
                    existing.KickoffUtc = null;
                existing.KickoffLocalDate = imported.KickoffLocalDate;
                existing.KickoffLocalTime = imported.KickoffLocalTime;
                existing.Status = imported.Status;
                existing.Round = imported.Round;
                existing.HomeScore = imported.HomeScore;
                existing.AwayScore = imported.AwayScore;
            }
        }
    }

    private async Task UpsertParticipationsAsync(
        HashSet<(Guid TeamId, Guid SeasonId)> importedParticipations,
        Guid seasonId,
        CancellationToken cancellationToken)
    {
        var existing = await db.TeamSeasons
            .Where(participation => participation.SeasonId == seasonId)
            .Select(participation => participation.TeamId)
            .ToHashSetAsync(cancellationToken);
        foreach (var (teamId, participationSeasonId) in importedParticipations)
        {
            if (participationSeasonId == seasonId && !existing.Contains(teamId))
                db.TeamSeasons.Add(new TeamSeason { TeamId = teamId, SeasonId = participationSeasonId });
        }
    }

    private async Task UpsertIdentitiesAsync(
        string competitionExternalId,
        Guid competitionId,
        string seasonExternalId,
        Guid seasonId,
        Dictionary<int, Team> teams,
        JsonElement[] matches,
        CancellationToken cancellationToken)
    {
        if (seasonExternalId == "43:3")
        {
            var oldIdentity = await db.ExternalIdentities.SingleOrDefaultAsync(
                x => x.Source == Source && x.EntityType == "season" && x.ExternalId == "3", cancellationToken);
            if (oldIdentity is not null)
            {
                if (oldIdentity.CanonicalId != seasonId)
                    throw new InvalidDataException("The legacy StatsBomb season identity points to a different canonical record.");
                oldIdentity.ExternalId = seasonExternalId;
            }
        }
        var externalIds = teams.Keys.Select(x => x.ToString(CultureInfo.InvariantCulture))
            .Concat(matches.Select(x => GetInt32(x, "match_id").ToString(CultureInfo.InvariantCulture)))
            .Append(competitionExternalId).Append(seasonExternalId).ToArray();
        var keys = await ExistingIdentitiesAsync(externalIds, cancellationToken);
        if (seasonExternalId == "43:3" && db.ExternalIdentities.Local.Any(
                x => x.Source == Source && x.EntityType == "season" && x.ExternalId == seasonExternalId))
            keys[("season", seasonExternalId)] = seasonId;
        AddIdentity("competition", competitionExternalId, competitionId, keys);
        AddIdentity("season", seasonExternalId, seasonId, keys);
        foreach (var (externalId, team) in teams)
            AddIdentity("team", externalId.ToString(CultureInfo.InvariantCulture), team.Id, keys);
        foreach (var match in matches)
        {
            var externalId = GetInt32(match, "match_id").ToString(CultureInfo.InvariantCulture);
            AddIdentity("match", externalId, StableId("match", externalId), keys);
        }
    }

    private async Task UpsertPlayerIdentitiesAsync(Dictionary<int, Player> players, CancellationToken ct)
    {
        var keys = await ExistingIdentitiesAsync(players.Keys.Select(x => x.ToString(CultureInfo.InvariantCulture)).ToArray(), ct);
        foreach (var (externalId, player) in players)
            AddIdentity("player", externalId.ToString(CultureInfo.InvariantCulture), player.Id, keys);
    }

    private async Task<Dictionary<(string, string), Guid>> ExistingIdentitiesAsync(string[] externalIds, CancellationToken ct)
    {
        var rows = await db.ExternalIdentities.AsNoTracking()
            .Where(x => x.Source == Source && externalIds.Contains(x.ExternalId))
            .Select(x => new { x.EntityType, x.ExternalId, x.CanonicalId }).ToListAsync(ct);
        return rows.ToDictionary(x => (x.EntityType, x.ExternalId), x => x.CanonicalId);
    }

    private void AddIdentity(string entityType, string externalId, Guid canonicalId, Dictionary<(string, string), Guid> keys)
    {
        if (keys.TryGetValue((entityType, externalId), out var existing))
        {
            if (existing != canonicalId)
                throw new InvalidDataException($"StatsBomb {entityType} identity '{externalId}' points to a different canonical record.");
            return;
        }
        keys.Add((entityType, externalId), canonicalId);
        db.ExternalIdentities.Add(new ExternalIdentity
        {
            Id = StableId("identity", $"{entityType}:{externalId}"),
            Source = Source,
            EntityType = entityType,
            ExternalId = externalId,
            CanonicalId = canonicalId
        });
    }

    private static Team GetTeam(
        JsonElement match,
        string teamProperty,
        string idProperty,
        string nameProperty,
        Dictionary<int, Team> teams)
    {
        var teamJson = match.GetProperty(teamProperty);
        var externalId = GetInt32(teamJson, idProperty);
        if (teams.TryGetValue(externalId, out var existing))
            return existing;

        var team = new Team
        {
            Id = StableId("team", externalId.ToString(CultureInfo.InvariantCulture)),
            Name = GetRequiredString(teamJson, nameProperty),
            ShortName = GetRequiredString(teamJson, nameProperty),
            CountryCode = CountryCode(GetString(teamJson, "country", "name"))
        };
        teams.Add(externalId, team);
        return team;
    }

    private static void AddEventPlayer(JsonElement sourceEvent, string property, Dictionary<int, Player> players)
    {
        if (TryGetObject(sourceEvent, property, out var player))
            AddPlayer(player, players);
    }

    private static void AddStartingPlayers(JsonElement sourceEvent, Dictionary<int, Player> players)
    {
        if (!TryGetObject(sourceEvent, "tactics", out var tactics) ||
            !TryGetArray(tactics, "lineup", out var lineup))
            return;

        foreach (var position in lineup.EnumerateArray())
            AddEventPlayer(position, "player", players);
    }

    private static void AddSubstitutePlayer(JsonElement sourceEvent, Dictionary<int, Player> players)
    {
        if (TryGetObject(sourceEvent, "substitution", out var substitution))
            AddEventPlayer(substitution, "replacement", players);
    }

    private static void AddPlayer(JsonElement playerJson, Dictionary<int, Player> players)
    {
        var externalId = GetInt32(playerJson, "id");
        if (players.ContainsKey(externalId))
            return;

        players.Add(externalId, new Player
        {
            Id = StableId("player", externalId.ToString(CultureInfo.InvariantCulture)),
            DisplayName = GetRequiredString(playerJson, "name")
        });
    }

    private static void AddLineupPlayer(JsonElement player, Dictionary<int, Player> players)
    {
        var externalId = GetInt32(player, "player_id");
        if (players.ContainsKey(externalId)) return;
        players.Add(externalId, new Player
        {
            Id = StableId("player", externalId.ToString(CultureInfo.InvariantCulture)),
            DisplayName = GetRequiredString(player, "player_name"),
            NationalityCode = CountryCode(GetString(player, "country", "name"))
        });
    }

    private static string? CountryCode(string? country) =>
        country is not null && CountryCodes.TryGetValue(country, out var code) ? code : null;

    private static IReadOnlyDictionary<string, string> BuildCountryCodes()
    {
        var codes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var culture in CultureInfo.GetCultures(CultureTypes.SpecificCultures))
        {
            var region = new RegionInfo(culture.Name);
            if (region.TwoLetterISORegionName.Length == 2 &&
                region.TwoLetterISORegionName.All(char.IsLetter))
                codes.TryAdd(region.EnglishName, region.TwoLetterISORegionName);
        }
        codes["England"] = "GB";
        codes["Scotland"] = "GB";
        codes["Wales"] = "GB";
        codes["Northern Ireland"] = "GB";
        codes["United States of America"] = "US";
        codes["Iran, Islamic Republic of"] = "IR";
        codes["Russia"] = "RU";
        return codes;
    }

    private static JsonElement[] ParseSourceArray(string json, string stage, string sourcePath, string? recordId) =>
        ValidateSourceData(stage, [sourcePath], recordId, () =>
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.EnumerateArray().Select(x => x.Clone()).ToArray();
        });

    private static T ValidateSourceData<T>(
        string stage,
        IReadOnlyList<string> sourceFiles,
        string? recordId,
        Func<T> validate)
    {
        try
        {
            return validate();
        }
        catch (ImportDataRejectedException)
        {
            throw;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or FormatException or
                                      KeyNotFoundException or InvalidOperationException or OverflowException)
        {
            throw new ImportDataRejectedException(stage, sourceFiles, recordId, error);
        }
    }

    private static string? GetCompetitionRecordId(JsonElement source)
    {
        var competitionId = GetSourceRecordId(source, "competition_id");
        var seasonId = GetSourceRecordId(source, "season_id");
        return competitionId is not null && seasonId is not null
            ? $"{competitionId}:{seasonId}"
            : competitionId ?? seasonId;
    }

    private static string? GetSourceRecordId(JsonElement source, string property) =>
        source.ValueKind == JsonValueKind.Object &&
        source.TryGetProperty(property, out var value) &&
        value.ValueKind is JsonValueKind.Number or JsonValueKind.String
            ? value.ToString()
            : null;

    private async Task<string> DownloadAsync(string path, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await http.GetStringAsync(path, ct);
            }
            catch (HttpRequestException error) when (attempt < 4 &&
                (error.StatusCode is null || (int)error.StatusCode == 429 || (int)error.StatusCode >= 500))
            {
                Console.Error.WriteLine($"Download {path} failed ({error.Message}); retry {attempt}/3.");
                await Task.Delay(TimeSpan.FromSeconds(attempt * 3), ct);
            }
        }
    }

    private sealed record MatchSource(int Id, string Version, int HomeTeamId, int AwayTeamId, string? DataVersion);
    private sealed record ParsedMatchData(Dictionary<int, Player> Players, List<MatchEvent> Events);

    private static Guid StableId(string entityType, string externalId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{Source}:{entityType}:{externalId}"));
        hash[6] = (byte)((hash[6] & 0x0F) | 0x50);
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
        return new Guid(hash[..16]);
    }

    private static int GetInt32(JsonElement element, string property) =>
        element.GetProperty(property).GetInt32();

    private static int? GetNullableInt32(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetInt32()
            : null;

    private static string GetRequiredString(JsonElement element, string property) =>
        GetString(element, property) ??
        throw new InvalidDataException($"StatsBomb data is missing the required '{property}' value.");

    private static string? GetString(JsonElement element, params string[] properties)
    {
        foreach (var property in properties)
        {
            if (element.ValueKind != JsonValueKind.Object ||
                !element.TryGetProperty(property, out element) ||
                element.ValueKind != JsonValueKind.Object && element.ValueKind != JsonValueKind.String)
                return null;
        }

        return element.ValueKind == JsonValueKind.String ? element.GetString() : null;
    }

    private static bool TryGetObject(JsonElement element, string property, out JsonElement value)
    {
        value = default;
        return element.ValueKind == JsonValueKind.Object &&
               element.TryGetProperty(property, out value) &&
               value.ValueKind == JsonValueKind.Object;
    }

    private static bool TryGetArray(JsonElement element, string property, out JsonElement value)
    {
        value = default;
        return element.ValueKind == JsonValueKind.Object &&
               element.TryGetProperty(property, out value) &&
               value.ValueKind == JsonValueKind.Array;
    }
}

public static class StatsBombEventMapper
{
    public static bool TryMap(JsonElement sourceEvent, out string type, out string detail)
    {
        type = string.Empty;
        detail = string.Empty;
        if (GetInt32(sourceEvent, "period") == 5)
            return false;

        var eventType = GetString(sourceEvent, "type", "name");
        if ((eventType == "Shot" && GetString(sourceEvent, "shot", "outcome", "name") == "Goal") ||
            eventType == "Own Goal For")
        {
            type = MatchEventType.Goal;
            detail = "Goal";
            return true;
        }

        var card = eventType switch
        {
            "Foul Committed" => GetString(sourceEvent, "foul_committed", "card", "name"),
            "Bad Behaviour" => GetString(sourceEvent, "bad_behaviour", "card", "name"),
            _ => null
        };
        if (card is "Yellow Card" or "Second Yellow")
        {
            type = MatchEventType.YellowCard;
            detail = card;
            return true;
        }

        return false;
    }

    private static string? GetString(JsonElement element, params string[] properties)
    {
        foreach (var property in properties)
        {
            if (element.ValueKind != JsonValueKind.Object ||
                !element.TryGetProperty(property, out element) ||
                element.ValueKind != JsonValueKind.Object && element.ValueKind != JsonValueKind.String)
                return null;
        }

        return element.ValueKind == JsonValueKind.String ? element.GetString() : null;
    }

    private static int? GetInt32(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object &&
        element.TryGetProperty(property, out var value) &&
        value.ValueKind == JsonValueKind.Number
            ? value.GetInt32()
            : null;
}

public sealed record ImportResult(int SeasonCount, int MatchCount, int ImportedMatchData, int SkippedMatchData, int ValidatedMatchData = 0);
