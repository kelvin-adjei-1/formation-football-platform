using System.Text.Json;

namespace FormationFootball.Ingestion.Worker;

public sealed class ImportDataRejectedException : Exception
{
    public ImportDataRejectedException(string stage, IReadOnlyList<string> sourceFiles, string? recordId, Exception innerException)
        : base($"Invalid source data during {stage}: {innerException.Message}", innerException)
    {
        Stage = stage;
        SourceFiles = sourceFiles.ToArray();
        RecordId = recordId;
    }

    public string Stage { get; }
    public IReadOnlyList<string> SourceFiles { get; }
    public string? RecordId { get; }
}

public sealed record ImportRejectReport(
    int SchemaVersion,
    DateTimeOffset GeneratedAtUtc,
    string Stage,
    IReadOnlyList<string> SourceFiles,
    string? RecordId,
    string Error);

public static class ImportRejectReportWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    public static async Task<string> WriteAsync(
        string path,
        ImportDataRejectedException rejection,
        CancellationToken cancellationToken)
    {
        var fullPath = Path.GetFullPath(path);
        var report = new ImportRejectReport(
            1,
            DateTimeOffset.UtcNow,
            rejection.Stage,
            rejection.SourceFiles,
            rejection.RecordId,
            rejection.InnerException?.Message ?? rejection.Message);

        await using var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await JsonSerializer.SerializeAsync(stream, report, JsonOptions, cancellationToken);
        return fullPath;
    }
}
