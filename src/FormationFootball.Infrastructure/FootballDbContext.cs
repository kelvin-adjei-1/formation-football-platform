using FormationFootball.Domain;
using Microsoft.EntityFrameworkCore;

namespace FormationFootball.Infrastructure;

public sealed class FootballDbContext(DbContextOptions<FootballDbContext> options) : DbContext(options)
{
    public DbSet<Competition> Competitions => Set<Competition>();
    public DbSet<Season> Seasons => Set<Season>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<Match> Matches => Set<Match>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Competition>().Property(x => x.Name).HasMaxLength(200);
        model.Entity<Competition>().Property(x => x.CountryCode).HasMaxLength(2);
        model.Entity<Season>().Property(x => x.Name).HasMaxLength(100);
        model.Entity<Season>().HasOne<Competition>().WithMany().HasForeignKey(x => x.CompetitionId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Season>().ToTable(t => t.HasCheckConstraint("ck_season_dates", "\"StartDate\" <= \"EndDate\""));
        model.Entity<Team>().Property(x => x.Name).HasMaxLength(200);
        model.Entity<Match>().HasOne<Season>().WithMany().HasForeignKey(x => x.SeasonId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Match>().HasOne(x => x.HomeTeam).WithMany().HasForeignKey(x => x.HomeTeamId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Match>().HasOne(x => x.AwayTeam).WithMany().HasForeignKey(x => x.AwayTeamId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Match>().Property(x => x.Status).HasMaxLength(20);
        model.Entity<Match>().HasIndex(x => new { x.KickoffUtc, x.Id });
        model.Entity<Match>().HasIndex(x => new { x.SeasonId, x.KickoffUtc, x.Id });
        model.Entity<Match>().ToTable(t =>
        {
            t.HasCheckConstraint("ck_match_distinct_teams", "\"HomeTeamId\" <> \"AwayTeamId\"");
            t.HasCheckConstraint("ck_match_score", "(\"Status\" = 'scheduled' AND \"HomeScore\" IS NULL AND \"AwayScore\" IS NULL) OR (\"Status\" = 'finished' AND \"HomeScore\" IS NOT NULL AND \"AwayScore\" IS NOT NULL AND \"HomeScore\" >= 0 AND \"AwayScore\" >= 0)");
        });
    }
}
