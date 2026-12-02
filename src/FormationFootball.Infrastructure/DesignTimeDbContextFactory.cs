using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FormationFootball.Infrastructure;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<FootballDbContext>
{
    public FootballDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Football")
            ?? "Host=localhost;Database=formationfootball;Username=postgres";
        return new FootballDbContext(new DbContextOptionsBuilder<FootballDbContext>().UseNpgsql(connection).Options);
    }
}
