using System.Net.Http.Headers;
using FormationFootball.Infrastructure;
using FormationFootball.Ingestion.Worker;
using Microsoft.EntityFrameworkCore;

var importOptions = ImporterOptions.Parse(args);
var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Football")
    ?? (importOptions.DryRun ? null : throw new InvalidOperationException("Set ConnectionStrings__Football to a PostgreSQL connection string."));
var optionsBuilder = new DbContextOptionsBuilder<FootballDbContext>();
if (connection is not null) optionsBuilder.UseNpgsql(connection);
var options = optionsBuilder.Options;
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
ImportResult result;
try
{
    result = await importer.ImportAllAsync(importOptions.RefreshEvents, importOptions.MaxMatches, cancellation.Token, importOptions.DryRun);
}
catch (ImportDataRejectedException error)
{
    Console.Error.WriteLine($"{error.Message} Source files: {string.Join(", ", error.SourceFiles)}; record: {error.RecordId ?? "unknown"}.");
    try
    {
        var reportPath = await ImportRejectReportWriter.WriteAsync(
            importOptions.RejectReportPath, error, CancellationToken.None);
        Console.Error.WriteLine($"Reject report written to {reportPath}.");
    }
    catch (IOException reportError)
    {
        Console.Error.WriteLine($"Could not write reject report to '{importOptions.RejectReportPath}': {reportError.Message}");
    }

    Environment.ExitCode = 1;
    return;
}

if (importOptions.DryRun)
    Console.WriteLine($"Dry run complete: checked {result.SeasonCount} seasons and {result.MatchCount} match records; validated {result.ValidatedMatchData} event/lineup pairs. No database was read or modified.");
else
    Console.WriteLine($"Catalogue: {result.SeasonCount} seasons, {result.MatchCount} matches. Match data imported: {result.ImportedMatchData}; already current: {result.SkippedMatchData}.");
