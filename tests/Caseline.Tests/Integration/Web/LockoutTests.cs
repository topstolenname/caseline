using System.Net;
using Caseline.Domain.Accounts;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Tests.Integration.Web;

/// <summary>REQ-03 (AC-7): lockout after three failures, for 120 minutes or until an administrator unlocks.</summary>
[TestFixture]
[Category("REQ-03")]
public class LockoutTests
{
    private CaselineWebFactory _app = null!;

    [OneTimeSetUp]
    public void Start() => _app = new CaselineWebFactory();

    [OneTimeTearDown]
    public void Stop() => _app.Dispose();

    private async Task FailPasswordAsync(TestAccount account, int times)
    {
        for (var i = 0; i < times; i++)
        {
            using var browser = _app.NewBrowser();
            await browser.SubmitPasswordAsync(account.UserName, "Wrong-Password-1!");
        }
    }

    [Test]
    public async Task Three_wrong_passwords_lock_the_account_for_at_least_120_minutes()
    {
        var account = await _app.CreateAccountAsync(Roles.Investigator);

        await FailPasswordAsync(account, 3);

        var user = await _app.LoadUserAsync(account.Id);
        Assert.That(user.LockoutEnd, Is.GreaterThanOrEqualTo(DateTimeOffset.UtcNow.AddMinutes(119)));

        using var browser = _app.NewBrowser();
        var (response, _) = await browser.SubmitPasswordAsync(account.UserName, account.Password);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the right password is refused while locked");
    }

    [Test]
    public async Task Two_wrong_passwords_do_not_lock_the_account()
    {
        var account = await _app.CreateAccountAsync(Roles.Investigator);

        await FailPasswordAsync(account, 2);

        using var browser = _app.NewBrowser();
        var (response, _) = await browser.SubmitPasswordAsync(account.UserName, account.Password);
        Assert.That(response.Headers.Location?.OriginalString, Is.EqualTo("/Account/Mfa"));
    }

    [Test]
    public async Task Wrong_MFA_codes_count_towards_lockout()
    {
        var account = await _app.CreateAccountAsync(Roles.Investigator);
        await FailPasswordAsync(account, 1);

        using var browser = _app.NewBrowser();
        await browser.SubmitPasswordAsync(account.UserName, account.Password);
        await browser.SubmitCodeAsync("000001");
        await browser.SubmitCodeAsync("000002");

        var user = await _app.LoadUserAsync(account.Id);
        Assert.That(user.LockoutEnd, Is.GreaterThan(DateTimeOffset.UtcNow.AddMinutes(119)));
    }

    [Test]
    public async Task An_administrator_can_unlock_another_account_and_it_is_audited()
    {
        var locked = await _app.CreateAccountAsync(Roles.Investigator);
        await FailPasswordAsync(locked, 3);
        var admin = await _app.CreateAccountAsync(Roles.Administrator);
        using var adminBrowser = await _app.SignedInBrowserAsync(admin);

        var (response, _) = await adminBrowser.PostFormAsync("/Admin/Users", new(),
            $"/Admin/Users?handler=Unlock&id={locked.Id}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        var user = await _app.LoadUserAsync(locked.Id);
        Assert.That(user.LockoutEnd is null || user.LockoutEnd < DateTimeOffset.UtcNow, Is.True);

        using var browser = _app.NewBrowser();
        var (password, _) = await browser.SubmitPasswordAsync(locked.UserName, locked.Password);
        Assert.That(password.Headers.Location?.OriginalString, Is.EqualTo("/Account/Mfa"));

        await using var db = SqlServerFixture.CreateAdminContext();
        Assert.That(await db.AuditRecords.AnyAsync(a =>
            a.EventType == "Admin.AccountUnlocked" && a.SubjectId == locked.Id && a.ActorId == admin.Id), Is.True);
    }

    [Test]
    [Category("REQ-11")]
    public async Task An_administrator_cannot_unlock_or_change_their_own_account()
    {
        var admin = await _app.CreateAccountAsync(Roles.Administrator);
        using var adminBrowser = await _app.SignedInBrowserAsync(admin);

        var (response, _) = await adminBrowser.PostFormAsync("/Admin/Users", new(),
            $"/Admin/Users?handler=Unlock&id={admin.Id}");

        Assert.That(response.Headers.Location?.AbsolutePath, Is.EqualTo("/Account/AccessDenied"));
        Assert.That((await _app.LoadUserAsync(admin.Id)).LockoutEnd, Is.Null);
    }

    [Test]
    public async Task There_is_no_self_service_unlock()
    {
        var account = await _app.CreateAccountAsync(Roles.Investigator);
        using var browser = await _app.SignedInBrowserAsync(account);

        foreach (var path in new[] { "/Account/Unlock", "/Account/ForgotPassword", "/Account/ResetPassword" })
        {
            var (response, _) = await browser.GetAsync(path);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), path);
        }
    }
}
