using System.Net;
using Caseline.Domain.Accounts;
using Caseline.Domain.Auditing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Caseline.Tests.Integration.Web;

/// <summary>Account administration: role checks, audited account changes, disabled accounts.</summary>
[TestFixture]
public class AccountAdministrationTests
{
    private CaselineWebFactory _app = null!;

    [OneTimeSetUp]
    public void Start() => _app = new CaselineWebFactory();

    [OneTimeTearDown]
    public void Stop() => _app.Dispose();

    [Test]
    [Category("REQ-09")]
    public async Task Staff_pages_require_sign_in()
    {
        using var browser = _app.NewBrowser();

        foreach (var path in new[] { "/Staff", "/Admin/Users", "/Admin/Users/Create" })
        {
            var (response, _) = await browser.GetAsync(path);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect), path);
            Assert.That(response.Headers.Location?.AbsolutePath, Is.EqualTo("/Account/SignIn"), path);
        }
    }

    [TestCase(Roles.IntakeSpecialist)]
    [TestCase(Roles.Investigator)]
    [TestCase(Roles.Supervisor)]
    [TestCase(Roles.Auditor)]
    [Category("REQ-09")]
    public async Task Only_administrators_can_open_or_use_account_administration(string role)
    {
        var account = await _app.CreateAccountAsync(role);
        var target = await _app.CreateAccountAsync(Roles.Investigator);
        using var browser = await _app.SignedInBrowserAsync(account);

        var (page, _) = await browser.GetAsync("/Admin/Users");
        // A forged POST using a token from a page this user can open.
        var (post, _) = await browser.PostFormAsync("/Staff", new(), $"/Admin/Users?handler=Disable&id={target.Id}");

        Assert.That(page.Headers.Location?.AbsolutePath, Is.EqualTo("/Account/AccessDenied"));
        Assert.That(post.Headers.Location?.AbsolutePath, Is.EqualTo("/Account/AccessDenied"));
        Assert.That((await _app.LoadUserAsync(target.Id)).IsDisabled, Is.False);
    }

    [Test]
    [Category("REQ-12")]
    [Category("REQ-19")]
    [Category("REQ-14")]
    [Category("REQ-15")]
    public async Task Creating_an_account_is_audited_and_records_the_user_type()
    {
        var admin = await _app.CreateAccountAsync(Roles.Administrator);
        using var browser = await _app.SignedInBrowserAsync(admin);
        var userName = $"new{Guid.NewGuid().ToString("N")[..8]}";

        var (response, html) = await browser.PostFormAsync("/Admin/Users/Create", new()
        {
            ["Input.UserName"] = userName,
            ["Input.DisplayName"] = "Casey Contractor",
            ["Input.UserType"] = ((int)UserType.Contractor).ToString(),
            ["Input.Role"] = Roles.Investigator,
        });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(html, Does.Contain("Temporary password"));

        await using var db = SqlServerFixture.CreateAdminContext();
        var user = await db.Users.SingleAsync(u => u.UserName == userName);
        Assert.That(user.UserType, Is.EqualTo(UserType.Contractor));

        var events = await db.AuditRecords.Where(a => a.SubjectId == user.Id).Select(a => new { a.EventType, a.ActorId }).ToListAsync();
        Assert.That(events.Select(e => e.EventType), Is.SupersetOf(new[]
        {
            "Account.UserCreated", "Account.UserRoleCreated", "Account.UserTokenCreated", "Admin.AccountCreated",
        }));
        Assert.That(events.Select(e => e.ActorId).Distinct(), Is.EqualTo(new[] { admin.Id }), "every record names the administrator");
    }

    [Test]
    [Category("REQ-12")]
    [Category("REQ-19")]
    public async Task Disabling_and_enabling_an_account_is_audited_and_a_disabled_account_cannot_sign_in()
    {
        var admin = await _app.CreateAccountAsync(Roles.Administrator);
        var target = await _app.CreateAccountAsync(Roles.Investigator);
        using var adminBrowser = await _app.SignedInBrowserAsync(admin);

        await adminBrowser.PostFormAsync("/Admin/Users", new(), $"/Admin/Users?handler=Disable&id={target.Id}");

        using (var browser = _app.NewBrowser())
        {
            var (response, html) = await browser.SubmitPasswordAsync(target.UserName, target.Password);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(html, Does.Contain("Sign-in failed"));
        }

        await adminBrowser.PostFormAsync("/Admin/Users", new(), $"/Admin/Users?handler=Enable&id={target.Id}");

        await using var db = SqlServerFixture.CreateAdminContext();
        var events = await db.AuditRecords.Where(a => a.SubjectId == target.Id)
            .Select(a => new { a.EventType, a.Details, a.Outcome }).ToListAsync();
        Assert.That(events.Select(e => e.EventType), Is.SupersetOf(new[]
        {
            "Admin.AccountDisabled", "Admin.AccountEnabled", "SignIn.NotAllowed",
        }));
        var disableRecord = events.First(e => e.EventType == "Account.UserModified" && e.Details!.Contains("IsDisabled"));
        Assert.That(disableRecord.Details, Does.Not.Contain("PasswordHash"),
            "only fields whose value changed are named, even though Identity marks every field modified");
    }

    [Test]
    [Category("REQ-12")]
    public async Task Removing_an_account_would_be_audited_automatically()
    {
        // The app offers no way to delete accounts (they are disabled instead),
        // but if one were deleted through Identity, the automatic rule records it.
        var target = await _app.CreateAccountAsync(Roles.Investigator);
        using (var scope = _app.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<Caseline.Web.Accounts.ApplicationUser>>();
            var result = await users.DeleteAsync((await users.FindByIdAsync(target.Id))!);
            Assert.That(result.Succeeded, Is.True);
        }

        await using var db = SqlServerFixture.CreateAdminContext();
        Assert.That(await db.AuditRecords.AnyAsync(a => a.EventType == "Account.UserRemoved" && a.SubjectId == target.Id), Is.True);
    }

    [Test]
    [Category("REQ-02")]
    [Category("REQ-12")]
    public async Task An_account_disabled_between_the_two_sign_in_steps_sees_no_setup_key_and_cannot_finish()
    {
        var target = await _app.CreateAccountAsync(Roles.Investigator);
        using var browser = _app.NewBrowser();
        await browser.SubmitPasswordAsync(target.UserName, target.Password);

        using (var scope = _app.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<Caseline.Web.Accounts.ApplicationUser>>();
            var user = await users.FindByIdAsync(target.Id);
            user!.IsDisabled = true;
            await users.UpdateAsync(user);
        }

        var (page, html) = await browser.GetAsync("/Account/Mfa");
        var (staff, _) = await browser.GetAsync("/Staff");

        Assert.That(page.Headers.Location?.OriginalString, Is.EqualTo("/Account/SignIn"));
        Assert.That(html, Does.Not.Contain("setup-key"));
        Assert.That(staff.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        await using var db = SqlServerFixture.CreateAdminContext();
        Assert.That(await db.AuditRecords.AnyAsync(a => a.EventType == "SignIn.NotAllowed" && a.SubjectId == target.Id), Is.True);
        Assert.That(await db.AuditRecords.AnyAsync(a => a.EventType == "SignIn.MfaFailed" && a.SubjectId == target.Id), Is.False);
    }

    [Test]
    [Category("REQ-12")]
    [Category("REQ-35")]
    public async Task A_failed_account_creation_leaves_no_partial_account_and_records_the_failure()
    {
        var admin = await _app.CreateAccountAsync(Roles.Administrator);
        var existing = await _app.CreateAccountAsync(Roles.Investigator);
        using var browser = await _app.SignedInBrowserAsync(admin);

        var (_, html) = await browser.PostFormAsync("/Admin/Users/Create", new()
        {
            ["Input.UserName"] = existing.UserName,
            ["Input.DisplayName"] = "Duplicate Person",
            ["Input.UserType"] = ((int)UserType.Employee).ToString(),
            ["Input.Role"] = Roles.Supervisor,
        });

        Assert.That(html, Does.Contain("already taken"));
        await using var db = SqlServerFixture.CreateAdminContext();
        Assert.That(await db.Users.CountAsync(u => u.UserName == existing.UserName), Is.EqualTo(1));
        Assert.That(await db.AuditRecords.AnyAsync(a =>
            a.EventType == "Admin.AccountCreated" && a.Outcome == AuditOutcome.Failure && a.ActorId == admin.Id), Is.True);
    }

    [Test]
    [Category("REQ-14")]
    public async Task The_create_form_offers_every_user_type_IA_4_4_lists_including_intern()
    {
        using var browser = await _app.SignedInBrowserAsync(await _app.CreateAccountAsync(Roles.Administrator));

        var (_, html) = await browser.GetAsync("/Admin/Users/Create");

        foreach (var type in Enum.GetValues<UserType>())
        {
            Assert.That(html, Does.Contain($"<option value=\"{(int)type}\">{type}</option>"), type.ToString());
        }

        Assert.That(Enum.GetNames<UserType>(), Is.EquivalentTo(new[] { "Employee", "Contractor", "Temporary", "Intern", "Vendor" }));
    }

    [Test]
    [Category("REQ-14")]
    [Category("REQ-20")]
    public async Task The_server_rejects_a_user_type_or_role_that_is_not_in_the_list()
    {
        var admin = await _app.CreateAccountAsync(Roles.Administrator);
        using var browser = await _app.SignedInBrowserAsync(admin);
        var userName = $"bad{Guid.NewGuid().ToString("N")[..8]}";

        var (_, html) = await browser.PostFormAsync("/Admin/Users/Create", new()
        {
            ["Input.UserName"] = userName,
            ["Input.DisplayName"] = "Valid Name",
            ["Input.UserType"] = "99",
            ["Input.Role"] = "SuperUser",
        });

        Assert.That(html, Does.Contain("Choose a user type from the list."));
        Assert.That(html, Does.Contain("Choose a role from the list."));
        await using var db = SqlServerFixture.CreateAdminContext();
        Assert.That(await db.Users.AnyAsync(u => u.UserName == userName), Is.False);
    }

    [Test]
    [Category("REQ-35")]
    public async Task An_account_change_whose_audit_record_cannot_be_written_does_not_happen()
    {
        var target = await _app.CreateAccountAsync(Roles.Investigator);

        // The same app, connected as a login that may not insert audit rows. The shared app login is never changed.
        using (var failing = new CaselineWebFactory { AppConnectionString = SqlServerFixture.NoAuditInsertConnectionString })
        using (var scope = failing.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<Caseline.Web.Accounts.ApplicationUser>>();
            var user = await users.FindByIdAsync(target.Id);
            user!.IsDisabled = true;

            Assert.ThrowsAsync<DbUpdateException>(() => users.UpdateAsync(user));
        }

        Assert.That((await _app.LoadUserAsync(target.Id)).IsDisabled, Is.False);
    }

    [Test]
    [Category("REQ-37")]
    public async Task Automatic_account_audit_records_name_changed_fields_but_never_their_values()
    {
        var target = await _app.CreateAccountAsync(Roles.Investigator);

        await using var db = SqlServerFixture.CreateAdminContext();
        var user = await db.Users.SingleAsync(u => u.Id == target.Id);
        var token = await db.UserTokens.SingleAsync(t => t.UserId == target.Id);
        var details = await db.AuditRecords.Where(a => a.SubjectId == target.Id && a.Details != null).Select(a => a.Details!).ToListAsync();

        Assert.That(details, Has.Some.StartsWith("Token="), "the details were decrypted, so the checks below mean something");
        Assert.That(details, Has.None.Contains(user.PasswordHash!));
        Assert.That(details, Has.None.Contains(user.SecurityStamp!));
        Assert.That(details, Has.None.Contains(token.Value!));
    }
}
