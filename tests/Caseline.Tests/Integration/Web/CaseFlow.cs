using System.Net;
using System.Text.RegularExpressions;
using Caseline.Domain.Complaints;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Tests.Integration.Web;

/// <summary>Drives the complaint and case pages the way a person would, for the M3 tests.</summary>
internal static partial class CaseFlow
{
    public static Dictionary<string, string> ValidComplaint(string narrative, string name = "Pat Example") => new()
    {
        ["Input.ComplainantName"] = name,
        ["Input.ContactEmail"] = "pat@example.test",
        ["Input.ContactPhone"] = "",
        ["Input.SubjectType"] = ((int)ComplaintSubjectType.InsuranceCompany).ToString(),
        ["Input.SubjectName"] = "Example Mutual (fictional)",
        ["Input.Narrative"] = narrative,
    };

    /// <summary>Files a complaint through the public form and returns its reference number.</summary>
    public static async Task<string> FileComplaintAsync(StaffBrowser anyone, string narrative)
    {
        var (posted, _) = await anyone.PostFormAsync("/Complaints/File", ValidComplaint(narrative));
        Assert.That(posted.StatusCode, Is.EqualTo(HttpStatusCode.Redirect), "complaint form");
        var (_, html) = await anyone.GetAsync(posted.Headers.Location!.OriginalString);
        var reference = ReferencePattern().Match(html);
        Assert.That(reference.Success, Is.True, "the confirmation page shows a reference number");
        return reference.Groups[1].Value;
    }

    public static async Task<int> ComplaintIdAsync(string reference)
    {
        await using var db = SqlServerFixture.CreateAdminContext();
        return await db.Complaints.Where(c => c.ReferenceNumber == reference).Select(c => c.Id).SingleAsync();
    }

    /// <summary>Files a complaint and has intake open a case for it. Returns the case id.</summary>
    public static async Task<int> OpenCaseAsync(StaffBrowser anyone, StaffBrowser intake, string narrative = "A synthetic complaint narrative for a test.")
    {
        var complaintId = await ComplaintIdAsync(await FileComplaintAsync(anyone, narrative));
        var (opened, _) = await intake.PostFormAsync($"/Intake/Complaint/{complaintId}", new() { ["Category"] = "1" });
        Assert.That(opened.StatusCode, Is.EqualTo(HttpStatusCode.Redirect), "open case");
        return int.Parse(opened.Headers.Location!.OriginalString.Split('/').Last());
    }

    /// <summary>Posts one case action, with the page's current version, as the given user.</summary>
    public static async Task<(HttpResponseMessage Response, string Html)> ActAsync(
        StaffBrowser who, int caseId, string handler, Dictionary<string, string>? fields = null, string? version = null)
    {
        var page = $"/Cases/Details/{caseId}";
        version ??= VersionOn((await who.GetAsync(page)).Html);
        var body = new Dictionary<string, string>(fields ?? []) { ["Version"] = version ?? "" };
        // The anti-forgery token comes from staff home (every signed-in page has one), so a user
        // who may not open the case page can still be shown trying to post to it.
        return await who.PostFormAsync("/Staff", body, $"{page}?handler={handler}");
    }

    /// <summary>Acts, then loads the case page so the one-time message is visible.</summary>
    public static async Task<string> ActAndReadAsync(StaffBrowser who, int caseId, string handler, Dictionary<string, string>? fields = null)
    {
        var (response, _) = await ActAsync(who, caseId, handler, fields);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect), $"{handler} should redirect back to the case");
        Assert.That(response.Headers.Location!.OriginalString, Does.Not.Contain("AccessDenied"), $"{handler} was forbidden");
        return (await who.GetAsync($"/Cases/Details/{caseId}")).Html;
    }

    public static string? VersionOn(string html)
    {
        var match = VersionPattern().Match(html);
        return match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value) : null;
    }

    public static bool IsAccessDenied(HttpResponseMessage response) =>
        response.StatusCode == HttpStatusCode.Redirect
        && response.Headers.Location!.OriginalString.Contains("/Account/AccessDenied");

    [GeneratedRegex("<strong class=\"reference\">(CJ-[A-Z0-9]{8})</strong>")]
    private static partial Regex ReferencePattern();

    [GeneratedRegex("name=\"Version\" value=\"([^\"]*)\"")]
    private static partial Regex VersionPattern();
}
