using System.Net;
using System.Text.RegularExpressions;

namespace Caseline.Tests.Integration.Web;

/// <summary>
/// Drives the app the way a browser does: reads the anti-forgery token from
/// each form before posting it, and keeps cookies between requests.
/// </summary>
public sealed partial class StaffBrowser(HttpClient client) : IDisposable
{
    public HttpClient Client { get; } = client;

    public async Task<(HttpResponseMessage Response, string Html)> GetAsync(string path)
    {
        var response = await Client.GetAsync(path);
        return (response, await response.Content.ReadAsStringAsync());
    }

    /// <summary>Loads <paramref name="formPage"/>, then posts the fields (plus its anti-forgery token) to <paramref name="action"/>.</summary>
    public async Task<(HttpResponseMessage Response, string Html)> PostFormAsync(
        string formPage, Dictionary<string, string> fields, string? action = null)
    {
        var (_, html) = await GetAsync(formPage);
        var token = TokenPattern().Match(html);
        Assert.That(token.Success, Is.True, $"No anti-forgery token on {formPage}");

        var body = new Dictionary<string, string>(fields) { ["__RequestVerificationToken"] = token.Groups[1].Value };
        var response = await Client.PostAsync(action ?? formPage, new FormUrlEncodedContent(body));
        return (response, await response.Content.ReadAsStringAsync());
    }

    public Task<(HttpResponseMessage Response, string Html)> SubmitPasswordAsync(string userName, string password) =>
        PostFormAsync("/Account/SignIn", new() { ["Input.UserName"] = userName, ["Input.Password"] = password });

    public Task<(HttpResponseMessage Response, string Html)> SubmitCodeAsync(string code) =>
        PostFormAsync("/Account/Mfa", new() { ["Input.Code"] = code });

    /// <summary>Completes both sign-in steps. On first sign-in, reads the setup key from the page.</summary>
    public async Task SignInAsync(TestAccount account, DateTimeOffset? codeTime = null)
    {
        var (password, _) = await SubmitPasswordAsync(account.UserName, account.Password);
        Assert.That(password.StatusCode, Is.EqualTo(HttpStatusCode.Redirect), "password step");

        if (account.Key is null)
        {
            var (_, mfaPage) = await GetAsync("/Account/Mfa");
            var key = SetupKeyPattern().Match(mfaPage);
            Assert.That(key.Success, Is.True, "first sign-in should show a setup key");
            account.Key = key.Groups[1].Value.Replace(" ", "").ToUpperInvariant();
        }

        var (mfa, _) = await SubmitCodeAsync(Totp.Code(account.Key, codeTime ?? DateTimeOffset.UtcNow));
        Assert.That(mfa.StatusCode, Is.EqualTo(HttpStatusCode.Redirect), "MFA step");
        Assert.That(mfa.Headers.Location?.OriginalString, Is.EqualTo("/Staff"));
    }

    public void Dispose() => Client.Dispose();

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenPattern();

    [GeneratedRegex("<code class=\"setup-key\">([a-z0-9 ]+)</code>")]
    private static partial Regex SetupKeyPattern();
}
