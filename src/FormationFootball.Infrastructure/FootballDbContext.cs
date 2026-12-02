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

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Competition>().Property(x => x.Name).HasMaxLength(200);
        model.Entity<Competition>().Property(x => x.ShortName).HasMaxLength(50);
        model.Entity<Competition>().Property(x => x.CountryCode).HasMaxLength(2);
        model.Entity<Competition>().Property(x => x.Type).HasMaxLength(50);
        model.Entity<Competition>().Property(x => x.Gender).HasMaxLength(20);
        model.Entity<Competition>().Property(x => x.IsActive).HasDefaultValue(true);
        model.Entity<Competition>().HasIndex(x => new { x.CountryCode, x.Type, x.IsActive });
        model.Entity<Season>().Property(x => x.Name).HasMaxLength(100);
        model.Entity<Season>().Property(x => x.Status).HasMaxLength(20).HasDefaultValue("active");
        model.Entity<Season>().HasOne<Competition>().WithMany().HasForeignKey(x => x.CompetitionId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Season>().HasIndex(x => new { x.CompetitionId, x.Name }).IsUnique();
        model.Entity<Season>().ToTable(t => t.HasCheckConstraint("ck_season_dates", "\"StartDate\" <= \"EndDate\""));
        model.Entity<Team>().Property(x => x.Name).HasMaxLength(200);
        model.Entity<Team>().Property(x => x.NormalizedName).HasComputedColumnSql("lower(btrim(\"Name\"))", stored: true);
        model.Entity<Team>().Property(x => x.ShortName).HasMaxLength(100);
        model.Entity<Team>().Property(x => x.CountryCode).HasMaxLength(2);
        model.Entity<Team>().HasIndex(x => x.NormalizedName);
        model.Entity<Player>().Property(x => x.DisplayName).HasMaxLength(200);
        model.Entity<Player>().Property(x => x.NormalizedDisplayName).HasComputedColumnSql("lower(btrim(\"DisplayName\"))", stored: true);
        model.Entity<Player>().Property(x => x.FirstName).HasMaxLength(100);
        model.Entity<Player>().Property(x => x.LastName).HasMaxLength(100);
        model.Entity<Player>().Property(x => x.NationalityCode).HasMaxLength(2);
        model.Entity<Player>().HasIndex(x => x.NormalizedDisplayName);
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
        model.Entity<Match>().HasIndex(x => new { x.KickoffUtc, x.Id });
        model.Entity<Match>().HasIndex(x => new { x.SeasonId, x.KickoffUtc, x.Id });
        model.Entity<Match>().HasIndex(x => new { x.HomeTeamId, x.KickoffUtc });
        model.Entity<Match>().HasIndex(x => new { x.AwayTeamId, x.KickoffUtc });
        model.Entity<Match>().ToTable(t =>
        {
            t.HasCheckConstraint("ck_match_distinct_teams", "\"HomeTeamId\" <> \"AwayTeamId\"");
            t.HasCheckConstraint("ck_match_score", "(\"Status\" = 'scheduled' AND \"HomeScore\" IS NULL AND \"AwayScore\" IS NULL) OR (\"Status\" = 'finished' AND \"HomeScore\" IS NOT NULL AND \"AwayScore\" IS NOT NULL AND \"HomeScore\" >= 0 AND \"AwayScore\" >= 0)");
        });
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
        SetAuditTimestamps();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        SetAuditTimestamps();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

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
}
