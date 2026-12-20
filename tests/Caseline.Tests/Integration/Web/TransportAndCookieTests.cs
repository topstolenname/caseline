using System.Net;
using System.Reflection;
using System.Security.Authentication;
using Caseline.Domain.Accounts;
using Caseline.Web.Configuration;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Caseline.Tests.Integration.Web;

/// <summary>REQ-22 (TLS and redirects) and REQ-23 (cookie flags, anti-forgery tokens).</summary>
[TestFixture]
public class TransportAndCookieTests
{
    private CaselineWebFactory _app = null!;

    [OneTimeSetUp]
    public void Start() => _app = new CaselineWebFactory();

    [OneTimeTearDown]
    public void Stop() => _app.Dispose();

    [Test]
    [Category("REQ-22")]
    public async Task Plain_HTTP_is_redirected_to_HTTPS()
    {
        using var client = _app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://localhost"),
            AllowAutoRedirect = false,
        });

        var response = await client.GetAsync("/Account/SignIn");

        Assert.That((int)response.StatusCode, Is.EqualTo(307).Or.EqualTo(308));
        Assert.That(response.Headers.Location?.Scheme, Is.EqualTo("https"));
    }

    [Test]
    [Category("REQ-22")]
    public async Task HTTPS_responses_tell_browsers_to_use_HTTPS_only()
    {
        // ASP.NET Core never sends HSTS to localhost, so use another host name.
        using var client = _app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://caseline.test"),
            AllowAutoRedirect = false,
        });

        var response = await client.GetAsync("/Account/SignIn");

        Assert.That(response.Headers.GetValues("Strict-Transport-Security").Single(), Does.Contain("max-age=31536000"));
    }

    /// <summary>
    /// Reads the HTTPS defaults the running app gave Kestrel, so the test fails
    /// if the line in Program.cs is removed, not only if the constant changes.
    /// Kestrel keeps those defaults in an internal property, read here by name;
    /// if a .NET update renames it, this test fails rather than passing silently.
    /// The handshake itself is in docs/evidence (TLS 1.0 and 1.1 refused).
    /// </summary>
    [Test]
    [Category("REQ-22")]
    public void Kestrel_is_configured_to_accept_only_TLS_1_2_and_1_3()
    {
        var kestrel = _app.Services.GetRequiredService<IOptions<KestrelServerOptions>>().Value;
        var defaults = typeof(KestrelServerOptions)
            .GetProperty("HttpsDefaults", BindingFlags.Instance | BindingFlags.NonPublic)?
            .GetValue(kestrel) as Action<HttpsConnectionAdapterOptions>;
        Assert.That(defaults, Is.Not.Null, "Kestrel's HTTPS defaults could not be read");

        var https = new HttpsConnectionAdapterOptions();
        defaults!(https);

        Assert.That(https.SslProtocols, Is.EqualTo(SslProtocols.Tls12 | SslProtocols.Tls13));
    }

    [Test]
    [Category("REQ-23")]
    public async Task Session_and_anti_forgery_cookies_are_Secure_HttpOnly_and_SameSite_Strict()
    {
        var account = await _app.CreateAccountAsync(Roles.Investigator);
        using var browser = _app.NewBrowser();

        var (signInPage, _) = await browser.GetAsync("/Account/SignIn");
        var (passwordStep, _) = await browser.SubmitPasswordAsync(account.UserName, account.Password);

        var cookies = signInPage.Headers.GetValues("Set-Cookie").Concat(passwordStep.Headers.GetValues("Set-Cookie")).ToList();
        var relevant = cookies.Where(c => c.StartsWith("Caseline.Antiforgery=") || c.StartsWith("Caseline.MfaPending=")).ToList();

        Assert.That(relevant, Has.Count.GreaterThanOrEqualTo(2));
        foreach (var cookie in relevant)
        {
            Assert.That(cookie, Does.Contain("secure").IgnoreCase, cookie);
            Assert.That(cookie, Does.Contain("httponly").IgnoreCase, cookie);
            Assert.That(cookie, Does.Contain("samesite=strict").IgnoreCase, cookie);
        }
    }

    [Test]
    [Category("REQ-23")]
    public async Task The_signed_in_session_cookie_is_Secure_HttpOnly_and_SameSite_Strict()
    {
        var account = await _app.CreateAccountAsync(Roles.Investigator);
        using var browser = _app.NewBrowser();
        await browser.SubmitPasswordAsync(account.UserName, account.Password);
        var (_, mfaPage) = await browser.GetAsync("/Account/Mfa");
        var key = System.Text.RegularExpressions.Regex.Match(mfaPage, "<code class=\"setup-key\">([a-z0-9 ]+)</code>")
            .Groups[1].Value.Replace(" ", "").ToUpperInvariant();

        var (response, _) = await browser.SubmitCodeAsync(Totp.Now(key));

        var session = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("Caseline.Session="));
        Assert.That(session, Does.Contain("secure").IgnoreCase);
        Assert.That(session, Does.Contain("httponly").IgnoreCase);
        Assert.That(session, Does.Contain("samesite=strict").IgnoreCase);
    }

    [Test]
    [Category("REQ-23")]
    public async Task The_one_time_message_cookie_is_Secure_HttpOnly_and_SameSite_Strict()
    {
        var admin = await _app.CreateAccountAsync(Roles.Administrator);
        var target = await _app.CreateAccountAsync(Roles.Investigator);
        using var browser = await _app.SignedInBrowserAsync(admin);

        var (response, _) = await browser.PostFormAsync("/Admin/Users", new(), $"/Admin/Users?handler=Disable&id={target.Id}");

        var notice = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("Caseline.Notice="));
        Assert.That(notice, Does.Contain("secure").IgnoreCase);
        Assert.That(notice, Does.Contain("httponly").IgnoreCase);
        Assert.That(notice, Does.Contain("samesite=strict").IgnoreCase);
    }

    [Test]
    [Category("REQ-23")]
    public async Task A_form_post_without_an_anti_forgery_token_is_rejected()
    {
        using var browser = _app.NewBrowser();
        await browser.GetAsync("/Account/SignIn");

        var response = await browser.Client.PostAsync("/Account/SignIn", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.UserName"] = "someone",
            ["Input.Password"] = "Something-1234!",
        }));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }
}
