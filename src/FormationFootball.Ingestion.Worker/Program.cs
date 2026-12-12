using System.Net.Http.Headers;
using FormationFootball.Infrastructure;
using FormationFootball.Ingestion.Worker;
using Microsoft.EntityFrameworkCore;

var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Football")
    ?? throw new InvalidOperationException("Set ConnectionStrings__Football to a PostgreSQL connection string.");
var refreshEvents = false;
int? maxMatches = null;
for (var index = 0; index < args.Length; index++)
{
    if (args[index] == "--refresh-events") refreshEvents = true;
    else if (args[index] == "--max-matches" && index + 1 < args.Length &&
             int.TryParse(args[++index], out var count) && count >= 0)
        maxMatches = count;
    else throw new ArgumentException("Usage: [--refresh-events] [--max-matches <nonnegative number>]");
}
var options = new DbContextOptionsBuilder<FootballDbContext>().UseNpgsql(connection).Options;
await using var db = new FootballDbContext(options);
using var http = new HttpClient
{
    BaseAddress = new Uri("https://raw.githubusercontent.com/statsbomb/open-data/master/"),
    Timeout = TimeSpan.FromMinutes(5)
};
http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("FormationFootballPlatform", "1.0"));

var importer = new StatsBombOpenDataImporter(db, http);
using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancellation.Cancel(); };
var result = await importer.ImportAllAsync(refreshEvents, maxMatches, cancellation.Token);
Console.WriteLine($"Catalogue: {result.SeasonCount} seasons, {result.MatchCount} matches. Match data imported: {result.ImportedMatchData}; already current: {result.SkippedMatchData}.");
