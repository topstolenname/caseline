using System.Net;
using Caseline.Domain.Accounts;
using Caseline.Domain.Auditing;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Tests.Integration.Web;

/// <summary>
/// The auditor's read-only view of the audit log (REQ-18, AU-7, AU-7(1)),
/// and who may open it (REQ-11, AU-9(4)).
/// </summary>
[TestFixture]
public class AuditLogTests
{
    private static readonly DateTimeOffset Day = new(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);
    private CaselineWebFactory _app = null!;
    private StaffBrowser _auditor = null!;
    private TestAccount _auditorAccount = null!;
    private TestAccount _person = null!;
    private string _subject = "";

    [OneTimeSetUp]
    public async Task StartAppAndAddRecords()
    {
        _app = new CaselineWebFactory();
        _auditorAccount = await _app.CreateAccountAsync(Roles.Auditor);
        _auditor = await _app.SignedInBrowserAsync(_auditorAccount);
        _person = await _app.CreateAccountAsync(Roles.Investigator);

        // Five synthetic records about one made-up subject, a day apart, written out of order.
        _subject = $"AUDTEST-{Guid.NewGuid().ToString("N")[..8]}";
        var someone = new AuditContext(_person.Id, "/tests", "192.0.2.10");
        await using var db = SqlServerFixture.CreateAppContext();
        db.AuditRecords.AddRange(
            AuditRecord.Create("Case.Routed", AuditOutcome.Success, someone, Day.AddDays(2), "Case", _subject, "Routed."),
            AuditRecord.Create("Case.Opened", AuditOutcome.Success, someone, Day, "Case", _subject, "Opened."),
            AuditRecord.Create("Case.NoteAdded", AuditOutcome.Denied, TestData.Context, Day.AddDays(3), "Case", _subject, "=HYPERLINK(\"http://example.test\")"),
            AuditRecord.Create("SignIn.Failed", AuditOutcome.Failure, TestData.Context, Day.AddDays(1), "UserName", _subject, "Unknown user name."),
            AuditRecord.Create("Case.Assigned", AuditOutcome.Success, someone, Day.AddDays(4).AddTicks(1234567), "Case", _subject, "Assigned."));
        await db.SaveChangesAsync();
    }

    [OneTimeTearDown]
    public void StopApp()
    {
        _auditor.Dispose();
        _app.Dispose();
    }

    private async Task<string> SearchAsync(string query)
    {
        var (response, html) = await _auditor.GetAsync($"/Audit?Search.Subject={_subject}&{query}");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), query);
        return html;
    }

    /// <summary>The event types in the results table, top to bottom.</summary>
    private static List<string> EventsIn(string html) =>
        System.Text.RegularExpressions.Regex.Matches(html, @"<td>((?:Case|SignIn)\.[A-Za-z]+)</td>").Select(m => m.Groups[1].Value).ToList();

    [Test]
    [Category("REQ-18")]
    [Category("REQ-25")]
    public async Task An_auditor_can_search_by_subject_and_sees_newest_first_by_default()
    {
        var html = await SearchAsync("");

        Assert.That(html, Does.Contain("5 matching records"));
        Assert.That(EventsIn(html), Is.EqualTo(new[] { "Case.Assigned", "Case.NoteAdded", "Case.Routed", "SignIn.Failed", "Case.Opened" }));
        Assert.That(html, Does.Contain("classification-confidential"), "the audit log is labelled Confidential (REQ-25)");
    }

    [Test]
    [Category("REQ-18")]
    public async Task The_audit_log_link_with_no_search_shows_records_and_no_error()
    {
        var (response, html) = await _auditor.GetAsync("/Audit");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(html, Does.Not.Contain("is not valid for"));
        Assert.That(html, Does.Contain("validation-summary-valid"), "the class site.css uses to hide the empty error box");
        Assert.That(html, Does.Contain("matching records. Page 1 of"));
        Assert.That(EventsIn(html), Is.Not.Empty);
    }

    [Test]
    [Category("REQ-18")]
    public async Task An_auditor_can_sort_oldest_first_or_by_event_type()
    {
        var oldest = EventsIn(await SearchAsync("Search.Sort=1"));
        var byType = EventsIn(await SearchAsync("Search.Sort=2"));

        Assert.That(oldest, Is.EqualTo(new[] { "Case.Opened", "SignIn.Failed", "Case.Routed", "Case.NoteAdded", "Case.Assigned" }));
        Assert.That(byType, Is.EqualTo(new[] { "Case.Assigned", "Case.NoteAdded", "Case.Opened", "Case.Routed", "SignIn.Failed" }));
    }

    [TestCase("Search.EventType=Case.", 4)]
    [TestCase("Search.EventType=SignIn.Failed", 1)]
    [TestCase("Search.Outcome=3", 1)] // Denied
    [TestCase("Search.From=2026-03-03&Search.To=2026-03-04", 2)]
    [TestCase("Search.From=2027-01-01", 0)]
    [TestCase("Search.From=2026-03-01&Search.To=9999-12-31", 5)] // the last possible date means no upper limit
    [Category("REQ-18")]
    public async Task An_auditor_can_filter_by_event_outcome_and_date(string query, int expected)
    {
        var html = await SearchAsync(query);

        Assert.That(html, Does.Contain($"{expected} matching records"));
    }

    [Test]
    [Category("REQ-18")]
    public async Task An_auditor_can_filter_by_user_name_and_sees_who_each_record_is_about()
    {
        var html = await SearchAsync($"Search.Actor={_person.UserName}");

        Assert.That(html, Does.Contain("3 matching records"));
        Assert.That(html, Does.Contain($"({_person.UserName})"), "the person's user name is shown, not only an id");
    }

    [Test]
    [Category("REQ-18")]
    [Category("REQ-17")]
    public async Task Searching_changes_no_audit_record_and_the_search_itself_is_audited()
    {
        await using var before = SqlServerFixture.CreateAdminContext();
        var snapshot = await before.AuditRecords.Where(a => a.SubjectId == _subject)
            .OrderBy(a => a.Id).Select(a => new { a.Id, a.EventType, a.OccurredAtUtc, a.Details }).ToListAsync();

        await SearchAsync("Search.Sort=3");

        await using var after = SqlServerFixture.CreateAdminContext();
        var now = await after.AuditRecords.Where(a => a.SubjectId == _subject)
            .OrderBy(a => a.Id).Select(a => new { a.Id, a.EventType, a.OccurredAtUtc, a.Details }).ToListAsync();
        Assert.That(now, Is.EqualTo(snapshot));
        var searches = await after.AuditRecords
            .Where(a => a.EventType == "Audit.Searched" && a.ActorId == _auditorAccount.Id).Select(a => a.Details).ToListAsync();
        Assert.That(searches, Has.Some.Contains(_subject));
    }

    [Test]
    [Category("REQ-18")]
    public async Task An_auditor_can_download_the_search_as_a_csv_report_that_cannot_run_formulas()
    {
        var (response, csv) = await _auditor.GetAsync($"/Audit?handler=Csv&Search.Subject={_subject}&Search.Sort=1");

        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/csv"));
        var lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.That(lines[0], Does.StartWith("Id,OccurredAtUtc,EventType"));
        Assert.That(lines, Has.Length.EqualTo(6), "header plus five records");
        Assert.That(lines[1], Does.Contain("\"2026-03-02T09:00:00.0000000Z\",\"Case.Opened\""), "oldest first, UTC");
        Assert.That(lines[5], Does.Contain("\"2026-03-06T09:00:00.1234567Z\",\"Case.Assigned\""), "the full stored precision, not rounded to milliseconds");
        Assert.That(csv, Does.Contain("\"'=HYPERLINK(\"\"http://example.test\"\")\""), "a formula is written as text");

        await using var db = SqlServerFixture.CreateAdminContext();
        Assert.That(await db.AuditRecords.AnyAsync(a => a.EventType == "Audit.Exported" && a.ActorId == _auditorAccount.Id), Is.True);
    }

    [TestCase("Search.Outcome=99", "Choose an outcome from the list.")]
    [TestCase("Search.Sort=9", "Choose a sort order from the list.")]
    [TestCase("Search.EventType=%3Cscript%3E", "Event types use letters, digits and dots only")]
    [TestCase("Search.From=not-a-date", "Enter the &#x27;from&#x27; date as YYYY-MM-DD.")]
    [TestCase("Search.From=2026-03-05&Search.To=2026-03-01", "The &#x27;to&#x27; date must be on or after the &#x27;from&#x27; date.")]
    [TestCase("Search.Page=0", "Page numbers start at 1.")]
    [Category("REQ-20")]
    [Category("REQ-21")]
    public async Task Invalid_search_values_are_refused_with_a_message_that_says_what_to_do(string query, string message)
    {
        var (response, html) = await _auditor.GetAsync($"/Audit?{query}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(html, Does.Contain(message));
        Assert.That(html, Does.Not.Contain("matching records"), "no search was run");
    }

    [TestCase(Roles.Administrator)]
    [TestCase(Roles.IntakeSpecialist)]
    [TestCase(Roles.Investigator)]
    [TestCase(Roles.Supervisor)]
    [Category("REQ-11")]
    [Category("REQ-09")]
    public async Task Only_auditors_can_open_the_audit_log(string role)
    {
        using var browser = await _app.SignedInBrowserAsync(await _app.CreateAccountAsync(role));

        var (page, pageHtml) = await browser.GetAsync($"/Audit?Search.Subject={_subject}");
        var (csv, _) = await browser.GetAsync($"/Audit?handler=Csv&Search.Subject={_subject}");

        Assert.That(CaseFlow.IsAccessDenied(page), Is.True, "page");
        Assert.That(CaseFlow.IsAccessDenied(csv), Is.True, "CSV");
        Assert.That(pageHtml, Does.Not.Contain(_subject));
    }
}
