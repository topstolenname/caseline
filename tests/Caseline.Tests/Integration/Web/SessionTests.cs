using System.Net;
using Caseline.Domain.Accounts;

namespace Caseline.Tests.Integration.Web;

/// <summary>REQ-06 (AC-12, SC-10): a session ends after 15 minutes of inactivity.</summary>
[TestFixture]
[Category("REQ-06")]
public class SessionTests
{
    [Test]
    public async Task A_session_ends_after_15_idle_minutes_and_the_user_must_sign_in_again()
    {
        using var app = new CaselineWebFactory();
        var account = await app.CreateAccountAsync(Roles.Investigator);
        using var browser = await app.SignedInBrowserAsync(account);

        app.Clock.Advance(TimeSpan.FromMinutes(15) + TimeSpan.FromSeconds(1));
        var (response, _) = await browser.GetAsync("/Staff");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(response.Headers.Location?.AbsolutePath, Is.EqualTo("/Account/SignIn"));
    }

    [Test]
    public async Task Activity_within_15_minutes_keeps_the_session_alive()
    {
        using var app = new CaselineWebFactory();
        var account = await app.CreateAccountAsync(Roles.Investigator);
        using var browser = await app.SignedInBrowserAsync(account);

        app.Clock.Advance(TimeSpan.FromMinutes(10));
        var (first, _) = await browser.GetAsync("/Staff");
        app.Clock.Advance(TimeSpan.FromMinutes(10));
        var (second, _) = await browser.GetAsync("/Staff");

        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK), "20 minutes in total, but never 15 idle");
    }

    [Test]
    public async Task The_session_cookie_is_not_persistent()
    {
        using var app = new CaselineWebFactory();
        var account = await app.CreateAccountAsync(Roles.Investigator);
        using var browser = app.NewBrowser();
        await browser.SubmitPasswordAsync(account.UserName, account.Password);
        var (_, mfaPage) = await browser.GetAsync("/Account/Mfa");
        var key = System.Text.RegularExpressions.Regex.Match(mfaPage, "<code class=\"setup-key\">([a-z0-9 ]+)</code>")
            .Groups[1].Value.Replace(" ", "").ToUpperInvariant();

        var (response, _) = await browser.SubmitCodeAsync(Totp.Now(key));

        var sessionCookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("Caseline.Session="));
        Assert.That(sessionCookie, Does.Not.Contain("expires=").IgnoreCase, "no expiry date means the browser drops it on close");
    }

    [Test]
    public async Task Opening_the_sign_out_address_does_not_claim_the_session_ended_and_the_button_ends_it()
    {
        using var app = new CaselineWebFactory();
        var account = await app.CreateAccountAsync(Roles.Investigator);
        using var browser = await app.SignedInBrowserAsync(account);

        var (_, typed) = await browser.GetAsync("/Account/SignOut");
        var (stillIn, _) = await browser.GetAsync("/Staff");
        Assert.That(typed, Does.Contain("You are still signed in").And.Not.Contain("You have signed out"));
        Assert.That(stillIn.StatusCode, Is.EqualTo(HttpStatusCode.OK), "a GET signs nobody out");

        var (posted, _) = await browser.PostFormAsync("/Account/SignOut", []);
        var (_, confirmation) = await browser.GetAsync(posted.Headers.Location!.OriginalString);
        var (afterwards, _) = await browser.GetAsync("/Staff");
        Assert.That(confirmation, Does.Contain("You have signed out"));
        Assert.That(afterwards.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(afterwards.Headers.Location?.AbsolutePath, Is.EqualTo("/Account/SignIn"));
    }
}
