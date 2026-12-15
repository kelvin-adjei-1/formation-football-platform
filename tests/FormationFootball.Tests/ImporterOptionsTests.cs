using FormationFootball.Ingestion.Worker;

namespace FormationFootball.Tests;

public sealed class ImporterOptionsTests
{
    [Fact]
    public void DryRunRequiresAMatchLimit()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            ImporterOptions.Parse(["--dry-run", "--reject-report", "rejects.json"]));

        Assert.Contains("--max-matches", exception.Message);
    }

    [Fact]
    public void DryRunAcceptsZeroAsACatalogueOnlyLimit()
    {
        var options = ImporterOptions.Parse(["--dry-run", "--max-matches", "0", "--reject-report", "rejects.json"]);

        Assert.True(options.DryRun);
        Assert.Equal(0, options.MaxMatches);
        Assert.Equal("rejects.json", options.RejectReportPath);
    }

    [Fact]
    public void DryRunCannotBeCombinedWithRefreshEvents()
    {
        Assert.Throws<ArgumentException>(() =>
            ImporterOptions.Parse(["--dry-run", "--refresh-events", "--max-matches", "1", "--reject-report", "rejects.json"]));
    }

    [Fact]
    public void RejectReportPathIsRequired()
    {
        Assert.Throws<ArgumentException>(() => ImporterOptions.Parse(["--max-matches", "1"]));
    }
}
