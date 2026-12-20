using System.Globalization;

namespace Caseline.Tests.Unit;

/// <summary>
/// REQ-33 (SA-22): nothing in use may be past its vendor's end of support.
/// Reads the table in docs/support-lifecycle.md, so the dates are checked against
/// today's date on every run, not only on the day they were written.
/// </summary>
[TestFixture]
[Category("REQ-33")]
public class SupportLifecycleTests
{
    /// <summary>How much warning an approaching end of support gives: the build fails this many days before it.</summary>
    private const int WarningDays = 60;

    /// <summary>Dates must be checked against their sources again at least this often.</summary>
    private const int RecheckDays = 365;

    private const string NoDate = "No announced date";

    private sealed record Row(string Component, string SupportEnds, DateOnly Checked);

    private static List<Row> Rows()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Caseline.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.That(directory, Is.Not.Null, "repository root (Caseline.slnx) not found");
        var lines = File.ReadAllLines(Path.Combine(directory!.FullName, "docs", "support-lifecycle.md"));

        // The first table: | Component | Version in use | Where | Support ends | Source | Checked |
        var header = Array.FindIndex(lines, l => l.StartsWith("| Component | Version in use |"));
        Assert.That(header, Is.GreaterThanOrEqualTo(0), "support table not found");
        return lines.Skip(header + 2)
            .TakeWhile(l => l.StartsWith('|'))
            .Select(l => l.Split('|').Select(c => c.Trim()).ToArray())
            .Select(c => new Row(c[1], c[4], DateOnly.ParseExact(c[6], "yyyy-MM-dd", CultureInfo.InvariantCulture)))
            .ToList();
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Test]
    public void No_component_is_within_60_days_of_its_end_of_support()
    {
        var rows = Rows();
        Assert.That(rows, Is.Not.Empty);

        Assert.Multiple(() =>
        {
            foreach (var row in rows.Where(r => r.SupportEnds != NoDate))
            {
                var ends = DateOnly.ParseExact(row.SupportEnds, "yyyy-MM-dd", CultureInfo.InvariantCulture);
                Assert.That(ends, Is.GreaterThan(Today.AddDays(WarningDays)),
                    $"{row.Component}: support ends {ends:yyyy-MM-dd}. Upgrade it, then update docs/support-lifecycle.md.");
            }
        });
    }

    [Test]
    public void Every_date_is_a_date_or_says_none_is_announced_and_was_checked_within_a_year()
    {
        Assert.Multiple(() =>
        {
            foreach (var row in Rows())
            {
                Assert.That(row.SupportEnds == NoDate
                    || DateOnly.TryParseExact(row.SupportEnds, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
                    Is.True, $"{row.Component}: \"{row.SupportEnds}\" is neither yyyy-MM-dd nor \"{NoDate}\"");
                Assert.That(row.Checked, Is.GreaterThan(Today.AddDays(-RecheckDays)),
                    $"{row.Component}: last checked {row.Checked:yyyy-MM-dd}. Check the vendor's source again.");
            }
        });
    }
}
