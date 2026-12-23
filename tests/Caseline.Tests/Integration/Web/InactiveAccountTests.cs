using System.Net;
using Caseline.Domain.Accounts;
using Caseline.Domain.Auditing;
using Caseline.Web.Accounts;
using Caseline.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Caseline.Tests.Integration.Web;

/// <summary>
/// REQ-13 (ENT-201 AC-2(3)): accounts unused for 90 days are disabled, by the
/// daily command and, if it has not run yet, at the next sign-in attempt.
/// Accounts are made "old" by moving their stored dates back, not by moving
/// the shared test clock forward, so other tests are not affected.
/// </summary>
[TestFixture]
[Category("REQ-13")]
public class InactiveAccountTests
{
    private CaselineWebFactory _app = null!;

    [OneTimeSetUp]
    public void Start() => _app = new CaselineWebFactory();

    [OneTimeTearDown]
    public void Stop() => _app.Dispose();

    private DateTimeOffset Now => _app.Clock.GetUtcNow();

    /// <summary>Sets an account's dates directly in the database, as if it were created and used that long ago.</summary>
    private static async Task SetDatesAsync(
        string userId, DateTimeOffset created, DateTimeOffset? lastSignIn, DateTimeOffset? enabled = null, bool disabled = false)
    {
        await using var db = SqlServerFixture.CreateAdminContext();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE AspNetUsers
            SET CreatedAtUtc = {created}, LastSignInAtUtc = {lastSignIn}, EnabledAtUtc = {enabled}, IsDisabled = {disabled}
            WHERE Id = {userId}
            """);
    }

    private static async Task<List<string>> EventsForAsync(string userId)
    {
        await using var db = SqlServerFixture.CreateAdminContext();
        return await db.AuditRecords.Where(a => a.SubjectId == userId)
            .OrderBy(a => a.Id).Select(a => a.EventType).ToListAsync();
    }

    [Test]
    public async Task A_new_account_records_when_it_was_created()
    {
        var before = Now;
        var account = await _app.CreateAccountAsync(Roles.Investigator);

        var user = await _app.LoadUserAsync(account.Id);
        Assert.That(user.CreatedAtUtc, Is.EqualTo(before).Within(TimeSpan.FromSeconds(1)));
    }

    [Test]
    public async Task An_account_unused_for_90_days_cannot_sign_in_and_is_disabled_at_the_attempt()
    {
        var account = await _app.CreateAccountAsync(Roles.Investigator);
        await SetDatesAsync(account.Id, created: Now.AddDays(-200), lastSignIn: Now.AddDays(-90));
        var stampBefore = (await _app.LoadUserAsync(account.Id)).SecurityStamp;

        using var browser = _app.NewBrowser();
        var (response, html) = await browser.SubmitPasswordAsync(account.UserName, account.Password);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "no redirect to the MFA step");
        Assert.That(html, Does.Contain("Sign-in failed"), "the same message as any other failure");
        var user = await _app.LoadUserAsync(account.Id);
        Assert.That(user.IsDisabled, Is.True);
        Assert.That(user.SecurityStamp, Is.Not.EqualTo(stampBefore), "any open session is ended");

        var events = await EventsForAsync(account.Id);
        Assert.That(events, Is.SupersetOf(new[] { InactiveAccounts.EventType, "SignIn.NotAllowed", "Account.UserModified" }));
        Assert.That(events, Does.Not.Contain("SignIn.PasswordAccepted"));
    }

    [Test]
    public async Task An_account_that_never_signed_in_is_disabled_90_days_after_it_was_created()
    {
        var account = await _app.CreateAccountAsync(Roles.Supervisor);
        await SetDatesAsync(account.Id, created: Now.AddDays(-90), lastSignIn: null);

        using var browser = _app.NewBrowser();
        var (_, html) = await browser.SubmitPasswordAsync(account.UserName, account.Password);

        Assert.That(html, Does.Contain("Sign-in failed"));
        Assert.That((await _app.LoadUserAsync(account.Id)).IsDisabled, Is.True);
    }

    [Test]
    public async Task An_account_used_89_days_ago_can_still_sign_in()
    {
        var account = await _app.CreateAccountAsync(Roles.Investigator);
        await SetDatesAsync(account.Id, created: Now.AddDays(-200), lastSignIn: Now.AddDays(-89));

        using var browser = _app.NewBrowser();
        var (response, _) = await browser.SubmitPasswordAsync(account.UserName, account.Password);

        Assert.That(response.Headers.Location?.OriginalString, Is.EqualTo("/Account/Mfa"));
        Assert.That((await _app.LoadUserAsync(account.Id)).IsDisabled, Is.False);
    }

    [Test]
    public async Task An_account_that_passes_the_limit_between_the_two_steps_is_refused_and_disabled_at_the_MFA_page()
    {
        var account = await _app.CreateAccountAsync(Roles.Investigator);
        await SetDatesAsync(account.Id, created: Now.AddDays(-200), lastSignIn: Now.AddDays(-89));
        using var browser = _app.NewBrowser();
        var (password, _) = await browser.SubmitPasswordAsync(account.UserName, account.Password);
        Assert.That(password.Headers.Location?.OriginalString, Is.EqualTo("/Account/Mfa"));

        await SetDatesAsync(account.Id, created: Now.AddDays(-200), lastSignIn: Now.AddDays(-90));
        var (page, html) = await browser.GetAsync("/Account/Mfa");

        Assert.That(page.Headers.Location?.OriginalString, Is.EqualTo("/Account/SignIn"));
        Assert.That(html, Does.Not.Contain("setup-key"), "a never-enrolled account would otherwise be shown its key");
        Assert.That((await _app.LoadUserAsync(account.Id)).IsDisabled, Is.True);
        Assert.That(await EventsForAsync(account.Id), Does.Contain(InactiveAccounts.EventType));
    }

    [Test]
    public async Task An_account_that_passes_the_limit_between_the_two_steps_is_disabled_when_it_submits_a_code()
    {
        var account = await _app.CreateAccountAsync(Roles.Investigator);
        await SetDatesAsync(account.Id, created: Now.AddDays(-200), lastSignIn: Now.AddDays(-89));
        using var browser = _app.NewBrowser();
        await browser.SubmitPasswordAsync(account.UserName, account.Password);

        await SetDatesAsync(account.Id, created: Now.AddDays(-200), lastSignIn: Now.AddDays(-90));
        // The token comes from the sign-in page so that the MFA page's GET never runs.
        var (post, _) = await browser.PostFormAsync("/Account/SignIn", new() { ["Input.Code"] = "000000" }, "/Account/Mfa");

        Assert.That(post.Headers.Location?.OriginalString, Is.EqualTo("/Account/SignIn"));
        Assert.That((await _app.LoadUserAsync(account.Id)).IsDisabled, Is.True);
        var events = await EventsForAsync(account.Id);
        Assert.That(events, Does.Contain(InactiveAccounts.EventType));
        Assert.That(events, Does.Not.Contain("SignIn.MfaFailed"), "refused before the code is checked");
    }

    [Test]
    public async Task The_daily_command_disables_only_accounts_past_the_limit_and_audits_each_one()
    {
        var old = await _app.CreateAccountAsync(Roles.Investigator);
        var neverUsed = await _app.CreateAccountAsync(Roles.Auditor);
        var recent = await _app.CreateAccountAsync(Roles.Investigator);
        var reEnabled = await _app.CreateAccountAsync(Roles.Investigator);
        var alreadyDisabled = await _app.CreateAccountAsync(Roles.Investigator);
        await SetDatesAsync(old.Id, Now.AddDays(-400), lastSignIn: Now.AddDays(-91));
        await SetDatesAsync(neverUsed.Id, Now.AddDays(-91), lastSignIn: null);
        await SetDatesAsync(recent.Id, Now.AddDays(-400), lastSignIn: Now.AddDays(-10));
        await SetDatesAsync(reEnabled.Id, Now.AddDays(-400), lastSignIn: Now.AddDays(-200), enabled: Now.AddDays(-1));
        await SetDatesAsync(alreadyDisabled.Id, Now.AddDays(-400), lastSignIn: Now.AddDays(-200), disabled: true);
        var oldStamp = (await _app.LoadUserAsync(old.Id)).SecurityStamp;

        var disabled = await DatabaseCommands.DisableInactiveAccountsAsync(
            SqlServerFixture.AdminConnectionString, SqlServerFixture.Settings, Now, NullLoggerFactory.Instance, TestKey.Cipher);

        var oldUser = await _app.LoadUserAsync(old.Id);
        var neverUsedUser = await _app.LoadUserAsync(neverUsed.Id);
        var recentUser = await _app.LoadUserAsync(recent.Id);
        var reEnabledUser = await _app.LoadUserAsync(reEnabled.Id);
        var alreadyDisabledEvents = await EventsForAsync(alreadyDisabled.Id);
        Assert.Multiple(() =>
        {
            Assert.That(disabled, Is.GreaterThanOrEqualTo(2));
            Assert.That(oldUser.IsDisabled, Is.True);
            Assert.That(oldUser.SecurityStamp, Is.Not.EqualTo(oldStamp), "any open session is ended");
            Assert.That(neverUsedUser.IsDisabled, Is.True);
            Assert.That(recentUser.IsDisabled, Is.False);
            Assert.That(reEnabledUser.IsDisabled, Is.False, "re-enabling restarts the count");
            Assert.That(alreadyDisabledEvents, Does.Not.Contain(InactiveAccounts.EventType));
        });

        await using var db = SqlServerFixture.CreateAdminContext();
        var record = await db.AuditRecords.SingleAsync(a => a.EventType == InactiveAccounts.EventType && a.SubjectId == old.Id);
        Assert.That(record.ActorId, Is.EqualTo(AuditContext.SystemActor));
        Assert.That(record.Location, Is.EqualTo(DatabaseCommands.DisableInactiveCommand));
        Assert.That(record.Details, Does.Contain("last active " + Now.AddDays(-91).ToString("yyyy-MM-dd")));
        var changes = await db.AuditRecords
            .Where(a => a.EventType == "Account.UserModified" && a.SubjectId == old.Id).Select(a => a.Details).ToListAsync();
        Assert.That(changes, Has.Some.Contains("IsDisabled"),
            "the automatic account-change record is written too (REQ-12)");
        Assert.That(await db.AuditRecords.AnyAsync(a => a.EventType == "Account.InactivityCheck"), Is.True);
    }

    [Test]
    public async Task An_administrator_can_re_enable_an_inactive_account_and_it_can_sign_in_again()
    {
        var admin = await _app.CreateAccountAsync(Roles.Administrator);
        var target = await _app.CreateAccountAsync(Roles.Investigator);
        await SetDatesAsync(target.Id, Now.AddDays(-400), lastSignIn: Now.AddDays(-120));
        using (var attempt = _app.NewBrowser())
        {
            await attempt.SubmitPasswordAsync(target.UserName, target.Password);
        }
        Assert.That((await _app.LoadUserAsync(target.Id)).IsDisabled, Is.True);

        using var adminBrowser = await _app.SignedInBrowserAsync(admin);
        await adminBrowser.PostFormAsync("/Admin/Users", new(), $"/Admin/Users?handler=Enable&id={target.Id}");

        var user = await _app.LoadUserAsync(target.Id);
        Assert.That(user.IsDisabled, Is.False);
        Assert.That(user.EnabledAtUtc, Is.EqualTo(Now).Within(TimeSpan.FromSeconds(1)));
        using var browser = _app.NewBrowser();
        var (response, _) = await browser.SubmitPasswordAsync(target.UserName, target.Password);
        Assert.That(response.Headers.Location?.OriginalString, Is.EqualTo("/Account/Mfa"),
            "without the re-enable date, the account would be disabled again at once");
    }
}
