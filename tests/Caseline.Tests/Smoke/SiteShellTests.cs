using Caseline.Web;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Caseline.Tests.Smoke;

/// <summary>
/// Checks that the app starts and that every page carries the demonstration
/// disclaimer required by the project's ground rules (handoff section 2, rule 3).
/// </summary>
[TestFixture]
public class SiteShellTests
{
    private WebApplicationFactory<Program> _factory = null!;

    [OneTimeSetUp]
    public void StartApp() => _factory = new WebApplicationFactory<Program>();

    [OneTimeTearDown]
    public void StopApp() => _factory.Dispose();

    [TestCase("/")]
    [TestCase("/Privacy")]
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
}
