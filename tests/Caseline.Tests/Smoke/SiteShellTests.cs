using Caseline.Web;

namespace Caseline.Tests.Smoke;

/// <summary>
/// Checks that the app starts and that every page carries the demonstration
/// disclaimer (see CLAUDE.md rule 4 and D-005).
/// </summary>
[TestFixture]
public class SiteShellTests
{
    private TestAppFactory _factory = null!;

    [OneTimeSetUp]
    public void StartApp() => _factory = new TestAppFactory();

    [OneTimeTearDown]
    public void StopApp() => _factory.Dispose();

    [TestCase("/")]
    [TestCase("/Privacy")]
    [TestCase("/Accessibility")]
    [TestCase("/Error")]
    public async Task Every_page_shows_the_demonstration_disclaimer(string path)
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync(path);
        var html = await response.Content.ReadAsStringAsync();

        Assert.That(response.IsSuccessStatusCode, Is.True, $"GET {path} returned {(int)response.StatusCode}");
        Assert.That(html, Does.Contain(SiteInfo.Disclaimer));
        Assert.That(html, Does.Contain(SiteInfo.AgencyName));
    }

    /// <summary>KITS 7025: every page links to the accessibility statement, which anyone can read.</summary>
    [TestCase("/")]
    [TestCase("/Privacy")]
    [TestCase("/Accessibility")]
    [TestCase("/Error")]
    [Category("REQ-27")]
    public async Task Every_page_links_to_the_accessibility_statement_and_it_needs_no_sign_in(string path)
    {
        using var client = _factory.CreateClient(new() { AllowAutoRedirect = false });

        var page = await client.GetAsync(path);
        var statement = await client.GetAsync("/Accessibility");

        Assert.That(await page.Content.ReadAsStringAsync(), Does.Contain("href=\"/Accessibility\""));
        Assert.That(statement.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.OK), "not a redirect to sign-in");
        Assert.That(await statement.Content.ReadAsStringAsync(), Does.Contain("<h1>Accessibility</h1>"));
    }
}
