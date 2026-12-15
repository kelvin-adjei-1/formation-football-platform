namespace FormationFootball.Ingestion.Worker;

public sealed record ImporterOptions(bool RefreshEvents, bool DryRun, int? MaxMatches, string RejectReportPath)
{
    public static ImporterOptions Parse(IReadOnlyList<string> args)
    {
        var refreshEvents = false;
        var dryRun = false;
        int? maxMatches = null;
        string? rejectReportPath = null;
        for (var index = 0; index < args.Count; index++)
        {
            if (args[index] == "--refresh-events")
                refreshEvents = true;
            else if (args[index] == "--dry-run")
                dryRun = true;
            else if (args[index] == "--max-matches" && index + 1 < args.Count &&
                     int.TryParse(args[++index], out var count) && count >= 0)
                maxMatches = count;
            else if (args[index] == "--reject-report" && index + 1 < args.Count &&
                     !string.IsNullOrWhiteSpace(args[index + 1]))
                rejectReportPath = args[++index];
            else
                throw new ArgumentException("Usage: --reject-report <path> [--refresh-events] [--dry-run --max-matches <nonnegative number>] [--max-matches <nonnegative number>]", nameof(args));
        }

        if (string.IsNullOrWhiteSpace(rejectReportPath))
            throw new ArgumentException("--reject-report <path> is required.", nameof(args));
        if (dryRun && !maxMatches.HasValue)
            throw new ArgumentException("--dry-run requires --max-matches <nonnegative number>.", nameof(args));
        if (dryRun && refreshEvents)
            throw new ArgumentException("--refresh-events cannot be combined with --dry-run; dry-run always downloads and validates the selected files.", nameof(args));

        return new ImporterOptions(refreshEvents, dryRun, maxMatches, rejectReportPath);
    }
}
