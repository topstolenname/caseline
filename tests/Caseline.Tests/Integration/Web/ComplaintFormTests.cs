using System.Net;
using Caseline.Domain.Auditing;
using Microsoft.EntityFrameworkCore;
using static Caseline.Tests.Integration.Web.CaseFlow;

namespace Caseline.Tests.Integration.Web;

/// <summary>The public complaint form: no sign-in, validated on the server, limited per address.</summary>
[TestFixture]
public class ComplaintFormTests
{
    private CaselineWebFactory _app = null!;

    [OneTimeSetUp]
    public void StartApp() => _app = new CaselineWebFactory();

    [OneTimeTearDown]
    public void StopApp() => _app.Dispose();

    [Test]
    [Category("REQ-05")]
    [Category("REQ-26")]
    public async Task Anyone_can_file_a_complaint_and_gets_a_reference_number()
    {
        using var browser = _app.NewBrowser();

        var reference = await FileComplaintAsync(browser, "The fictional insurer did not answer my synthetic claim.");

        await using var db = SqlServerFixture.CreateAdminContext();
        Assert.That(await db.Complaints.AnyAsync(c => c.ReferenceNumber == reference), Is.True);
        Assert.That(await db.AuditRecords.AnyAsync(a =>
            a.EventType == "Complaint.Submitted" && a.SubjectId == reference && a.ActorId == AuditContext.Anonymous), Is.True);
    }

    [TestCase("Input.ComplainantName", "Pat\u001BExample", "Remove special control characters")]
    [TestCase("Input.SubjectName", "Example\u0007Mutual", "Remove special control characters")]
    [TestCase("Input.ContactEmail", "pat\u001B@example.test", "Remove special control characters")]
    [TestCase("Input.ContactEmail", "pat\r\n@example.test", "Remove special control characters")]
    [TestCase("Input.SubjectType", "99", "Choose who the complaint is about from the list.")]
    [TestCase("Input.Narrative", "Too short.", "Describe what happened in 20 to 4,000 characters.")]
    [TestCase("Input.ContactEmail", "not-an-email", "Enter an email address like name@example.com.")]
    [TestCase("Input.ContactPhone", "call me maybe", "Enter a phone number using digits")]
    [TestCase("Input.SubjectName", "", "Enter the name of the company or person.")]
    [Category("REQ-20")]
    [Category("REQ-21")]
    public async Task Invalid_input_is_refused_with_a_message_that_says_how_to_fix_it(string field, string value, string message)
    {
        using var browser = _app.NewBrowser();
        var name = $"Validation Person {Guid.NewGuid().ToString("N")[..6]}";
        var fields = ValidComplaint("A synthetic complaint narrative for validation.", name);
        fields[field] = value;

        var (response, html) = await browser.PostFormAsync("/Complaints/File", fields);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the form is shown again");
        Assert.That(html, Does.Contain(message));
        await using var db = SqlServerFixture.CreateAdminContext();
        Assert.That(await db.Complaints.AnyAsync(c => c.ComplainantName == name), Is.False, "nothing was saved");
    }

    [Test]
    [Category("REQ-20")]
    public async Task A_NUL_character_is_refused_before_the_page_runs_and_nothing_is_saved()
    {
        // ASP.NET Core answers 400 with no body before the page's own validation runs (D-025).
        using var browser = _app.NewBrowser();
        var name = $"Nul Person {Guid.NewGuid().ToString("N")[..6]}";
        var fields = ValidComplaint("A synthetic complaint narrative for validation.", name);
        fields["Input.SubjectName"] = "Example\u0000Mutual";

        var (response, _) = await browser.PostFormAsync("/Complaints/File", fields);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await using var db = SqlServerFixture.CreateAdminContext();
        Assert.That(await db.Complaints.AnyAsync(c => c.ComplainantName == name), Is.False);
    }

    [Test]
    [Category("REQ-20")]
    public async Task A_complaint_needs_an_email_address_or_a_phone_number()
    {
        using var browser = _app.NewBrowser();
        var fields = ValidComplaint("A synthetic complaint narrative for validation.");
        fields["Input.ContactEmail"] = "";

        var (_, html) = await browser.PostFormAsync("/Complaints/File", fields);

        Assert.That(html, Does.Contain("Enter an email address or a phone number"));
    }

    [Test]
    [Category("REQ-20")]
    public async Task One_address_can_submit_the_form_only_a_limited_number_of_times()
    {
        using var limited = new CaselineWebFactory { ComplaintSubmissionLimit = 2 };
        using var browser = limited.NewBrowser();

        await FileComplaintAsync(browser, "First synthetic complaint narrative.");
        await FileComplaintAsync(browser, "Second synthetic complaint narrative.");
        // Another spelling of the same address must not get a fresh allowance.
        var (third, text) = await browser.PostFormAsync("/Complaints/File", ValidComplaint("Third synthetic complaint narrative."), "/complaints/file/");

        Assert.That(third.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
        Assert.That(text, Does.Contain("Please wait a few minutes"));
    }

    [Test]
    [Category("REQ-20")]
    public async Task A_submission_with_no_client_address_is_refused_rather_than_sharing_one_limit()
    {
        using var noAddress = new CaselineWebFactory { NoClientAddress = true };
        using var browser = noAddress.NewBrowser();
        const string narrative = "A synthetic complaint narrative with no client address 6612.";

        var (response, _) = await browser.PostFormAsync("/Complaints/File", ValidComplaint(narrative));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        await using var db = SqlServerFixture.CreateAdminContext();
        // Narratives are encrypted (REQ-24), so they are compared here, after decryption, not in SQL.
        var narratives = await db.Complaints.Select(c => c.Narrative).ToListAsync();
        Assert.That(narratives, Has.None.EqualTo(narrative));
    }
}
