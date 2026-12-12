using FormationFootball.Domain;
using Microsoft.EntityFrameworkCore;

namespace FormationFootball.Infrastructure;

public sealed class FootballDbContext(DbContextOptions<FootballDbContext> options) : DbContext(options)
{
    public DbSet<Competition> Competitions => Set<Competition>();
    public DbSet<Season> Seasons => Set<Season>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<Player> Players => Set<Player>();
    public DbSet<TeamSeason> TeamSeasons => Set<TeamSeason>();
    public DbSet<ExternalIdentity> ExternalIdentities => Set<ExternalIdentity>();
    public DbSet<Match> Matches => Set<Match>();
    public DbSet<MatchEvent> MatchEvents => Set<MatchEvent>();
    public DbSet<StatsBombMatchData> StatsBombMatchData => Set<StatsBombMatchData>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Competition>().Property(x => x.Name).HasMaxLength(200);
        model.Entity<Competition>().Property(x => x.ShortName).HasMaxLength(50);
        model.Entity<Competition>().Property(x => x.CountryCode).HasMaxLength(2);
        model.Entity<Competition>().Property(x => x.Type).HasMaxLength(50);
        model.Entity<Competition>().Property(x => x.Gender).HasMaxLength(20);
        model.Entity<Competition>().Property(x => x.IsActive).HasDefaultValue(true).ValueGeneratedNever();
        model.Entity<Competition>().HasIndex(x => new { x.CountryCode, x.Type, x.IsActive });
        model.Entity<Competition>().HasIndex(x => new { x.Name, x.Id });
        model.Entity<Season>().Property(x => x.Name).HasMaxLength(100);
        model.Entity<Season>().Property(x => x.Status).HasMaxLength(20).HasDefaultValue(SeasonStatus.Active);
        model.Entity<Season>().HasOne<Competition>().WithMany().HasForeignKey(x => x.CompetitionId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Season>().HasIndex(x => new { x.CompetitionId, x.Name }).IsUnique();
        model.Entity<Season>().HasIndex(x => new { x.CompetitionId, x.Status, x.StartDate, x.Id });
        model.Entity<Season>().ToTable(t =>
        {
            t.HasCheckConstraint("ck_season_dates", "\"StartDate\" <= \"EndDate\"");
            t.HasCheckConstraint(
                "ck_season_status",
                $"\"Status\" IN ('{SeasonStatus.Upcoming}', '{SeasonStatus.Active}', '{SeasonStatus.Completed}', '{SeasonStatus.Unknown}')");
        });
        model.Entity<Team>().Property(x => x.Name).HasMaxLength(200);
        model.Entity<Team>().Property(x => x.NormalizedName).HasComputedColumnSql("lower(btrim(\"Name\"))", stored: true);
        model.Entity<Team>().Property(x => x.ShortName).HasMaxLength(100);
        model.Entity<Team>().Property(x => x.CountryCode).HasMaxLength(2);
        model.Entity<Team>().HasIndex(x => x.NormalizedName);
        model.Entity<Team>().HasIndex(x => new { x.Name, x.Id });
        model.Entity<Team>().HasIndex(x => new { x.CountryCode, x.Name, x.Id });
        model.Entity<Player>().Property(x => x.DisplayName).HasMaxLength(200);
        model.Entity<Player>().Property(x => x.NormalizedDisplayName).HasComputedColumnSql("lower(btrim(\"DisplayName\"))", stored: true);
        model.Entity<Player>().Property(x => x.FirstName).HasMaxLength(100);
        model.Entity<Player>().Property(x => x.LastName).HasMaxLength(100);
        model.Entity<Player>().Property(x => x.NationalityCode).HasMaxLength(2);
        model.Entity<Player>().HasIndex(x => x.NormalizedDisplayName);
        model.Entity<Player>().HasIndex(x => new { x.DisplayName, x.Id });
        model.Entity<TeamSeason>().HasKey(x => new { x.TeamId, x.SeasonId });
        model.Entity<TeamSeason>().Property(x => x.ParticipationState).HasMaxLength(20);
        model.Entity<TeamSeason>().HasOne<Team>().WithMany().HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<TeamSeason>().HasOne<Season>().WithMany().HasForeignKey(x => x.SeasonId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<TeamSeason>().HasIndex(x => x.SeasonId);
        model.Entity<ExternalIdentity>().Property(x => x.Source).HasMaxLength(100);
        model.Entity<ExternalIdentity>().Property(x => x.EntityType).HasMaxLength(50);
        model.Entity<ExternalIdentity>().Property(x => x.ExternalId).HasMaxLength(200);
        model.Entity<ExternalIdentity>().HasIndex(x => new { x.Source, x.EntityType, x.ExternalId }).IsUnique();
        model.Entity<ExternalIdentity>().HasIndex(x => new { x.EntityType, x.CanonicalId });
        model.Entity<Match>().HasOne<Season>().WithMany().HasForeignKey(x => x.SeasonId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Match>().HasOne(x => x.HomeTeam).WithMany().HasForeignKey(x => x.HomeTeamId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Match>().HasOne(x => x.AwayTeam).WithMany().HasForeignKey(x => x.AwayTeamId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Match>().Property(x => x.Status).HasMaxLength(20);
        model.Entity<Match>().Property(x => x.Round).HasMaxLength(100);
        model.Entity<Match>().Property(x => x.KickoffSortUtc).HasComputedColumnSql(
            "COALESCE(\"KickoffUtc\", (\"KickoffLocalDate\" + COALESCE(\"KickoffLocalTime\", TIME '00:00')) AT TIME ZONE 'UTC')", stored: true);
        model.Entity<Match>().HasIndex(x => new { x.KickoffSortUtc, x.Id });
        model.Entity<Match>().HasIndex(x => new { x.SeasonId, x.KickoffSortUtc, x.Id });
        model.Entity<Match>().HasIndex(x => new { x.HomeTeamId, x.KickoffUtc });
        model.Entity<Match>().HasIndex(x => new { x.AwayTeamId, x.KickoffUtc });
        model.Entity<Match>().ToTable(t =>
        {
            t.HasCheckConstraint("ck_match_distinct_teams", "\"HomeTeamId\" <> \"AwayTeamId\"");
            t.HasCheckConstraint("ck_match_kickoff", "\"KickoffUtc\" IS NOT NULL OR \"KickoffLocalDate\" IS NOT NULL");
            t.HasCheckConstraint(
                "ck_match_score",
                $"(\"Status\" IN ('{MatchStatus.Scheduled}', '{MatchStatus.Postponed}', '{MatchStatus.Cancelled}') AND \"HomeScore\" IS NULL AND \"AwayScore\" IS NULL) OR (\"Status\" = '{MatchStatus.Finished}' AND \"HomeScore\" IS NOT NULL AND \"AwayScore\" IS NOT NULL AND \"HomeScore\" >= 0 AND \"AwayScore\" >= 0)");
        });
        model.Entity<MatchEvent>().Property(x => x.Type).HasMaxLength(30);
        model.Entity<MatchEvent>().Property(x => x.Detail).HasMaxLength(200);
        model.Entity<MatchEvent>().HasOne<Match>().WithMany().HasForeignKey(x => x.MatchId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<MatchEvent>().HasOne<Team>().WithMany().HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<MatchEvent>().HasOne<Player>().WithMany().HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<MatchEvent>().HasIndex(x => new { x.MatchId, x.Minute, x.Id });
        model.Entity<MatchEvent>().ToTable(t =>
        {
            t.HasCheckConstraint("ck_match_event_minute", "\"Minute\" >= 0");
            t.HasCheckConstraint(
                "ck_match_event_type",
                $"\"Type\" IN ('{MatchEventType.Goal}', '{MatchEventType.YellowCard}')");
        });
        model.Entity<StatsBombMatchData>().HasKey(x => x.MatchId);
        model.Entity<StatsBombMatchData>().HasOne<Match>().WithOne().HasForeignKey<StatsBombMatchData>(x => x.MatchId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<StatsBombMatchData>().Property(x => x.EventsJson).HasColumnType("jsonb");
        model.Entity<StatsBombMatchData>().Property(x => x.LineupJson).HasColumnType("jsonb");
        foreach (var entityType in model.Model.GetEntityTypes().Where(x => typeof(IAuditedRecord).IsAssignableFrom(x.ClrType)))
        {
            model.Entity(entityType.ClrType).Property(nameof(IAuditedRecord.CreatedAtUtc))
                .HasDefaultValueSql("CURRENT_TIMESTAMP");
            model.Entity(entityType.ClrType).Property(nameof(IAuditedRecord.UpdatedAtUtc))
                .HasDefaultValueSql("CURRENT_TIMESTAMP");
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ValidateCanonicalReferences();
        SetAuditTimestamps();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        await ValidateCanonicalReferencesAsync(cancellationToken);
        SetAuditTimestamps();
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ValidateCanonicalReferences()
    {
        ValidateDomainRules();
        var identities = ChangeTracker.Entries<ExternalIdentity>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified)
            .Select(entry => entry.Entity)
            .ToArray();

        foreach (var group in identities.GroupBy(identity => identity.EntityType, StringComparer.Ordinal))
        {
            var ids = group.Select(identity => identity.CanonicalId).Distinct().ToArray();
            var knownIds = group.Key switch
            {
                "competition" => GetKnownCanonicalIds(Competitions, ids),
                "season" => GetKnownCanonicalIds(Seasons, ids),
                "team" => GetKnownCanonicalIds(Teams, ids),
                "player" => GetKnownCanonicalIds(Players, ids),
                "match" => GetKnownCanonicalIds(Matches, ids),
                _ => throw new InvalidOperationException($"Unsupported external identity entity type '{group.Key}'.")
            };

            if (ids.Any(id => !knownIds.Contains(id)))
                throw new InvalidOperationException($"An external identity of type '{group.Key}' references a missing canonical record.");
        }

        ValidateMatchParticipation();
        ValidateDeletedRelationships();
    }

    private async Task ValidateCanonicalReferencesAsync(CancellationToken cancellationToken)
    {
        ValidateDomainRules();
        var identities = ChangeTracker.Entries<ExternalIdentity>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified)
            .Select(entry => entry.Entity)
            .ToArray();

        foreach (var group in identities.GroupBy(identity => identity.EntityType, StringComparer.Ordinal))
        {
            var ids = group.Select(identity => identity.CanonicalId).Distinct().ToArray();
            var knownIds = group.Key switch
            {
                "competition" => await GetKnownCanonicalIdsAsync(Competitions, ids, cancellationToken),
                "season" => await GetKnownCanonicalIdsAsync(Seasons, ids, cancellationToken),
                "team" => await GetKnownCanonicalIdsAsync(Teams, ids, cancellationToken),
                "player" => await GetKnownCanonicalIdsAsync(Players, ids, cancellationToken),
                "match" => await GetKnownCanonicalIdsAsync(Matches, ids, cancellationToken),
                _ => throw new InvalidOperationException($"Unsupported external identity entity type '{group.Key}'.")
            };

            if (ids.Any(id => !knownIds.Contains(id)))
                throw new InvalidOperationException($"An external identity of type '{group.Key}' references a missing canonical record.");
        }

        await ValidateMatchParticipationAsync(cancellationToken);
        await ValidateDeletedRelationshipsAsync(cancellationToken);
    }

    private void ValidateDomainRules()
    {
        foreach (var entry in ChangeTracker.Entries<Season>()
                     .Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            if (!SeasonRules.IsValidStatus(entry.Entity.Status))
                throw new InvalidOperationException($"Season '{entry.Entity.Id}' has unsupported status '{entry.Entity.Status}'.");
        }

        foreach (var entry in ChangeTracker.Entries<Match>()
                     .Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            var match = entry.Entity;
            if (!MatchRules.IsValid(match.HomeTeamId, match.AwayTeamId, match.Status, match.HomeScore, match.AwayScore))
                throw new InvalidOperationException($"Match '{match.Id}' has an invalid team, status, or score combination.");
        }

        foreach (var entry in ChangeTracker.Entries<MatchEvent>()
                     .Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            var matchEvent = entry.Entity;
            if (!MatchEventRules.IsValid(matchEvent.Type, matchEvent.Minute))
                throw new InvalidOperationException($"Match event '{matchEvent.Id}' has unsupported type '{matchEvent.Type}' or invalid minute '{matchEvent.Minute}'.");

            var match = Matches.Find(matchEvent.MatchId)
                ?? throw new InvalidOperationException($"Match event '{matchEvent.Id}' references a missing match.");
            if (matchEvent.TeamId != match.HomeTeamId && matchEvent.TeamId != match.AwayTeamId)
                throw new InvalidOperationException($"Match event '{matchEvent.Id}' references a team outside the match.");
        }
    }

    private HashSet<Guid> GetKnownCanonicalIds<TEntity>(IQueryable<TEntity> records, Guid[] requestedIds)
        where TEntity : class
    {
        var knownIds = records
            .Where(record => requestedIds.Contains(EF.Property<Guid>(record, nameof(Competition.Id))))
            .Select(record => EF.Property<Guid>(record, nameof(Competition.Id)))
            .ToHashSet();
        MergeTrackedIds<TEntity>(knownIds);
        return knownIds;
    }

    private async Task<HashSet<Guid>> GetKnownCanonicalIdsAsync<TEntity>(
        IQueryable<TEntity> records,
        Guid[] requestedIds,
        CancellationToken cancellationToken)
        where TEntity : class
    {
        var knownIds = await records
            .Where(record => requestedIds.Contains(EF.Property<Guid>(record, nameof(Competition.Id))))
            .Select(record => EF.Property<Guid>(record, nameof(Competition.Id)))
            .ToHashSetAsync(cancellationToken);
        MergeTrackedIds<TEntity>(knownIds);
        return knownIds;
    }

    private void MergeTrackedIds<TEntity>(HashSet<Guid> knownIds)
        where TEntity : class
    {
        foreach (var entry in ChangeTracker.Entries<TEntity>())
        {
            var id = (Guid)entry.Property(nameof(Competition.Id)).CurrentValue!;
            if (entry.State == EntityState.Deleted)
                knownIds.Remove(id);
            else if (entry.State != EntityState.Detached)
                knownIds.Add(id);
        }
    }

    private void ValidateMatchParticipation()
    {
        var matches = ChangeTracker.Entries<Match>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified)
            .Select(entry => entry.Entity)
            .ToArray();
        if (matches.Length == 0)
            return;

        var seasonIds = matches.Select(match => match.SeasonId).Distinct().ToArray();
        var teamIds = matches.SelectMany(match => new[] { match.HomeTeamId, match.AwayTeamId }).Distinct().ToArray();
        var participations = TeamSeasons
            .Where(row => seasonIds.Contains(row.SeasonId) && teamIds.Contains(row.TeamId))
            .Select(row => new { row.TeamId, row.SeasonId })
            .AsEnumerable()
            .Select(row => new TeamSeasonKey(row.TeamId, row.SeasonId))
            .ToHashSet();
        MergeTrackedParticipations(participations);
        EnsureMatchParticipation(matches, participations);
    }

    private async Task ValidateMatchParticipationAsync(CancellationToken cancellationToken)
    {
        var matches = ChangeTracker.Entries<Match>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified)
            .Select(entry => entry.Entity)
            .ToArray();
        if (matches.Length == 0)
            return;

        var seasonIds = matches.Select(match => match.SeasonId).Distinct().ToArray();
        var teamIds = matches.SelectMany(match => new[] { match.HomeTeamId, match.AwayTeamId }).Distinct().ToArray();
        var rows = await TeamSeasons
            .Where(row => seasonIds.Contains(row.SeasonId) && teamIds.Contains(row.TeamId))
            .Select(row => new { row.TeamId, row.SeasonId })
            .ToListAsync(cancellationToken);
        var participations = rows
            .Select(row => new TeamSeasonKey(row.TeamId, row.SeasonId))
            .ToHashSet();
        MergeTrackedParticipations(participations);
        EnsureMatchParticipation(matches, participations);
    }

    private void MergeTrackedParticipations(HashSet<TeamSeasonKey> participations)
    {
        foreach (var entry in ChangeTracker.Entries<TeamSeason>())
        {
            var key = new TeamSeasonKey(entry.Entity.TeamId, entry.Entity.SeasonId);
            if (entry.State == EntityState.Deleted)
                participations.Remove(key);
            else if (entry.State != EntityState.Detached)
                participations.Add(key);
        }
    }

    private static void EnsureMatchParticipation(IEnumerable<Match> matches, HashSet<TeamSeasonKey> participations)
    {
        foreach (var match in matches)
        {
            if (!participations.Contains(new TeamSeasonKey(match.HomeTeamId, match.SeasonId)) ||
                !participations.Contains(new TeamSeasonKey(match.AwayTeamId, match.SeasonId)))
            {
                throw new InvalidOperationException(
                    $"Both teams in match '{match.Id}' must participate in season '{match.SeasonId}'.");
            }
        }
    }

    private void ValidateDeletedRelationships()
    {
        ValidateDeletedIdentityTargets<Competition>("competition");
        ValidateDeletedIdentityTargets<Season>("season");
        ValidateDeletedIdentityTargets<Team>("team");
        ValidateDeletedIdentityTargets<Player>("player");
        ValidateDeletedIdentityTargets<Match>("match");

        var deletedParticipations = ChangeTracker.Entries<TeamSeason>()
            .Where(entry => entry.State == EntityState.Deleted)
            .Select(entry => new TeamSeasonKey(entry.Entity.TeamId, entry.Entity.SeasonId));
        foreach (var participation in deletedParticipations)
            EnsureParticipationHasNoMatches(participation);
    }

    private async Task ValidateDeletedRelationshipsAsync(CancellationToken cancellationToken)
    {
        await ValidateDeletedIdentityTargetsAsync<Competition>("competition", cancellationToken);
        await ValidateDeletedIdentityTargetsAsync<Season>("season", cancellationToken);
        await ValidateDeletedIdentityTargetsAsync<Team>("team", cancellationToken);
        await ValidateDeletedIdentityTargetsAsync<Player>("player", cancellationToken);
        await ValidateDeletedIdentityTargetsAsync<Match>("match", cancellationToken);

        var deletedParticipations = ChangeTracker.Entries<TeamSeason>()
            .Where(entry => entry.State == EntityState.Deleted)
            .Select(entry => new TeamSeasonKey(entry.Entity.TeamId, entry.Entity.SeasonId))
            .ToArray();
        foreach (var participation in deletedParticipations)
            await EnsureParticipationHasNoMatchesAsync(participation, cancellationToken);
    }

    private void ValidateDeletedIdentityTargets<TEntity>(string entityType)
        where TEntity : class
    {
        var deletedIds = ChangeTracker.Entries<TEntity>()
            .Where(entry => entry.State == EntityState.Deleted)
            .Select(entry => (Guid)entry.Property(nameof(Competition.Id)).CurrentValue!)
            .Distinct()
            .ToArray();
        if (deletedIds.Length == 0)
            return;

        var references = ExternalIdentities
            .Where(identity => identity.EntityType == entityType && deletedIds.Contains(identity.CanonicalId))
            .Select(identity => new { identity.Id, identity.CanonicalId })
            .ToDictionary(identity => identity.Id, identity => identity.CanonicalId);
        MergeTrackedIdentityReferences(references, entityType, deletedIds);
        if (references.Count != 0)
            throw new InvalidOperationException($"Cannot delete a canonical {entityType} record while external identities reference it.");
    }

    private async Task ValidateDeletedIdentityTargetsAsync<TEntity>(string entityType, CancellationToken cancellationToken)
        where TEntity : class
    {
        var deletedIds = ChangeTracker.Entries<TEntity>()
            .Where(entry => entry.State == EntityState.Deleted)
            .Select(entry => (Guid)entry.Property(nameof(Competition.Id)).CurrentValue!)
            .Distinct()
            .ToArray();
        if (deletedIds.Length == 0)
            return;

        var rows = await ExternalIdentities
            .Where(identity => identity.EntityType == entityType && deletedIds.Contains(identity.CanonicalId))
            .Select(identity => new { identity.Id, identity.CanonicalId })
            .ToListAsync(cancellationToken);
        var references = rows.ToDictionary(identity => identity.Id, identity => identity.CanonicalId);
        MergeTrackedIdentityReferences(references, entityType, deletedIds);
        if (references.Count != 0)
            throw new InvalidOperationException($"Cannot delete a canonical {entityType} record while external identities reference it.");
    }

    private void MergeTrackedIdentityReferences(
        Dictionary<Guid, Guid> references,
        string entityType,
        Guid[] deletedIds)
    {
        foreach (var entry in ChangeTracker.Entries<ExternalIdentity>())
        {
            var currentMatches = entry.Entity.EntityType == entityType &&
                                 deletedIds.Contains(entry.Entity.CanonicalId);
            var originalMatches = entry.State == EntityState.Modified &&
                                  entry.Property(identity => identity.EntityType).OriginalValue == entityType &&
                                  deletedIds.Contains(entry.Property(identity => identity.CanonicalId).OriginalValue);
            if (entry.State == EntityState.Deleted || originalMatches)
                references.Remove(entry.Entity.Id);
            if (entry.State != EntityState.Deleted && currentMatches)
                references[entry.Entity.Id] = entry.Entity.CanonicalId;
        }
    }

    private void EnsureParticipationHasNoMatches(TeamSeasonKey participation)
    {
        var matchIds = Matches
            .Where(match => match.SeasonId == participation.SeasonId &&
                            (match.HomeTeamId == participation.TeamId || match.AwayTeamId == participation.TeamId))
            .Select(match => match.Id)
            .ToHashSet();
        MergeTrackedMatchReferences(matchIds, participation);
        if (matchIds.Count != 0)
            throw new InvalidOperationException(
                $"Cannot remove team '{participation.TeamId}' from season '{participation.SeasonId}' while matches reference the participation.");
    }

    private async Task EnsureParticipationHasNoMatchesAsync(
        TeamSeasonKey participation,
        CancellationToken cancellationToken)
    {
        var matchIds = await Matches
            .Where(match => match.SeasonId == participation.SeasonId &&
                            (match.HomeTeamId == participation.TeamId || match.AwayTeamId == participation.TeamId))
            .Select(match => match.Id)
            .ToHashSetAsync(cancellationToken);
        MergeTrackedMatchReferences(matchIds, participation);
        if (matchIds.Count != 0)
            throw new InvalidOperationException(
                $"Cannot remove team '{participation.TeamId}' from season '{participation.SeasonId}' while matches reference the participation.");
    }

    private void MergeTrackedMatchReferences(HashSet<Guid> matchIds, TeamSeasonKey participation)
    {
        foreach (var entry in ChangeTracker.Entries<Match>())
        {
            var originalMatches = entry.State is EntityState.Deleted or EntityState.Modified &&
                                  MatchParticipatesIn(
                                      entry.Property(match => match.SeasonId).OriginalValue,
                                      entry.Property(match => match.HomeTeamId).OriginalValue,
                                      entry.Property(match => match.AwayTeamId).OriginalValue,
                                      participation);
            var currentMatches = MatchParticipatesIn(
                entry.Entity.SeasonId,
                entry.Entity.HomeTeamId,
                entry.Entity.AwayTeamId,
                participation);
            if (originalMatches)
                matchIds.Remove(entry.Entity.Id);
            if (entry.State != EntityState.Deleted && currentMatches)
                matchIds.Add(entry.Entity.Id);
        }
    }

    private static bool MatchParticipatesIn(
        Guid seasonId,
        Guid homeTeamId,
        Guid awayTeamId,
        TeamSeasonKey participation) =>
        seasonId == participation.SeasonId &&
        (homeTeamId == participation.TeamId || awayTeamId == participation.TeamId);

    private void SetAuditTimestamps()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var entry in ChangeTracker.Entries<IAuditedRecord>())
        {
            if (entry.State == EntityState.Added)
                entry.Entity.CreatedAtUtc = now;
            if (entry.State is EntityState.Added or EntityState.Modified)
                entry.Entity.UpdatedAtUtc = now;
        }
    }

    private readonly record struct TeamSeasonKey(Guid TeamId, Guid SeasonId);
}
