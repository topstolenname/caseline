using System.Net;
using System.Text.RegularExpressions;
using Caseline.Web;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Caseline.Tests.Smoke;

/// <summary>Public pages that need no database, and what users see when something fails.</summary>
[TestFixture]
public partial class PublicFormAndErrorTests
{
    [Test]
    [Category("REQ-05")]
    public async Task The_public_complaint_form_shows_the_public_system_notice_before_the_form()
    {
        using var factory = new TestAppFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        var page = await client.GetAsync("/Complaints/File");
        var html = await page.Content.ReadAsStringAsync();
        Assert.That(page.IsSuccessStatusCode, Is.True, html.Length > 3000 ? html[..3000] : html);

        // AC-8, public systems: prohibited use, monitoring and consent, and the authorized uses.
        var notice = html.IndexOf("Notice to users of this public form", StringComparison.Ordinal);
        Assert.That(notice, Is.GreaterThan(0));
        Assert.That(html, Does.Contain("Unauthorized use or abuse of this system is prohibited and subject to criminal prosecution."));
        Assert.That(html, Does.Contain("may be monitored and logged. By using it, you consent to that monitoring and logging."));
        Assert.That(html, Does.Contain("That is its only authorized use."));
        Assert.That(html, Does.Contain("href=\"/Privacy\""));
        Assert.That(notice, Is.LessThan(html.IndexOf("<form method=\"post\" class=\"form\"", StringComparison.Ordinal)), "notice comes first");
        Assert.That(html, Does.Contain(SiteInfo.Disclaimer));
    }

    [Test]
    [Category("REQ-21")]
    public async Task When_the_database_is_unreachable_users_see_a_plain_error_page_with_no_internals()
    {
        // Production settings, and a database server that does not exist.
        using var factory = new TestAppFactory()
            .With("environment", "Production")
            .With("ConnectionStrings:App", "Server=tcp:127.0.0.1,1;Database=none;Connect Timeout=2;Encrypt=True;TrustServerCertificate=True");
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
        });
        var form = await client.GetStringAsync("/Complaints/File");
        var token = TokenPattern().Match(form).Groups[1].Value;

        var response = await client.PostAsync("/Complaints/File", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Input.ComplainantName"] = "Pat Example",
            ["Input.ContactEmail"] = "pat@example.test",
            ["Input.SubjectType"] = "1",
            ["Input.SubjectName"] = "Example Mutual (fictional)",
            ["Input.Narrative"] = "A synthetic complaint narrative for the error test.",
        }));
        var html = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
        Assert.That(html, Does.Contain("Something went wrong"));
        Assert.That(html, Does.Contain("quote the reference below"));
        foreach (var internals in new[] { "SqlException", "Exception", "at Caseline.", "Microsoft.Data", "127.0.0.1", "Stack" })
        {
            Assert.That(html, Does.Not.Contain(internals), internals);
        }
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenPattern();
}
