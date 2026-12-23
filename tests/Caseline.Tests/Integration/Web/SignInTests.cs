using System.Net;
using Caseline.Domain.Accounts;
using Caseline.Domain.Auditing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Caseline.Tests.Integration.Web;

/// <summary>Staff sign-in: unique accounts, MFA, notice, last-used display, no echo.</summary>
[TestFixture]
public class SignInTests
{
    private CaselineWebFactory _app = null!;

    [OneTimeSetUp]
    public void Start() => _app = new CaselineWebFactory();

    [OneTimeTearDown]
    public void Stop() => _app.Dispose();

    [Test]
    [Category("REQ-01")]
    public async Task A_user_name_can_belong_to_only_one_account()
    {
        var first = await _app.CreateAccountAsync(Roles.Investigator);

        using var scope = _app.Services.CreateScope();
        var accounts = scope.ServiceProvider.GetRequiredService<Caseline.Web.Accounts.AccountService>();
        var second = await accounts.CreateAsync(first.UserName, "Another Person", UserType.Employee, Roles.Investigator,
            CaselineWebFactory.Password);

        Assert.That(second.Succeeded, Is.False);
        Assert.That(second.Errors.Select(e => e.Code), Does.Contain("DuplicateUserName"));
    }

    [TestCase(Roles.IntakeSpecialist)]
    [TestCase(Roles.Investigator)]
    [TestCase(Roles.Supervisor)]
    [TestCase(Roles.Administrator)]
    [TestCase(Roles.Auditor)]
    [Category("REQ-02")]
    public async Task A_correct_password_alone_does_not_give_a_session(string role)
    {
        var account = await _app.CreateAccountAsync(role);
        using var browser = _app.NewBrowser();

        var (password, _) = await browser.SubmitPasswordAsync(account.UserName, account.Password);
        var (staff, _) = await browser.GetAsync("/Staff");

        Assert.That(password.Headers.Location?.OriginalString, Is.EqualTo("/Account/Mfa"));
        Assert.That(staff.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        Assert.That(staff.Headers.Location?.AbsolutePath, Is.EqualTo("/Account/SignIn"));
    }

    [Test]
    [Category("REQ-02")]
    public async Task First_sign_in_enrols_an_authenticator_and_later_sign_ins_ask_for_its_code()
    {
        var account = await _app.CreateAccountAsync(Roles.Supervisor);

        using (var first = await _app.SignedInBrowserAsync(account))
        {
            var (staff, _) = await first.GetAsync("/Staff");
            Assert.That(staff.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }

        Assert.That((await _app.LoadUserAsync(account.Id)).MfaEnrolled, Is.True);

        using var second = _app.NewBrowser();
        await second.SubmitPasswordAsync(account.UserName, account.Password);
        var (_, mfaPage) = await second.GetAsync("/Account/Mfa");
        Assert.That(mfaPage, Does.Not.Contain("setup-key"), "the setup key is shown only before enrolment");
    }

    [Test]
    [Category("REQ-02")]
    public async Task A_wrong_code_does_not_give_a_session()
    {
        var account = await _app.CreateAccountAsync(Roles.Investigator);
        using var browser = _app.NewBrowser();
        await browser.SubmitPasswordAsync(account.UserName, account.Password);

        var (response, html) = await browser.SubmitCodeAsync("000000");
        var (staff, _) = await browser.GetAsync("/Staff");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(html, Does.Contain("That code did not match"));
        Assert.That(staff.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
    }

    [Test]
    [Category("REQ-04")]
    public async Task The_sign_in_page_shows_the_system_use_notice_before_the_form()
    {
        using var browser = _app.NewBrowser();
        var (_, html) = await browser.GetAsync("/Account/SignIn");

        Assert.Multiple(() =>
        {
            Assert.That(html, Does.Contain("Only authorized users may access this system."));
            Assert.That(html, Does.Contain("you represent that you are authorized"));
            Assert.That(html, Does.Contain("prohibited and may be subject to criminal prosecution"));
            Assert.That(html, Does.Contain("monitored and logged").And.Contain("consent to that monitoring and logging"));
            Assert.That(html, Does.Contain("Commonwealth of Juniper Insurance Bureau").And.Contain("demonstration system"));
            Assert.That(html, Does.Contain("href=\"/Privacy\""));
            Assert.That(html.IndexOf("Notice to users"), Is.LessThan(html.IndexOf("<form")), "notice comes before the form");
        });
    }

    [Test]
    [Category("REQ-07")]
    public async Task After_sign_in_the_user_sees_when_their_account_was_last_used()
    {
        var account = await _app.CreateAccountAsync(Roles.IntakeSpecialist);

        using (var first = await _app.SignedInBrowserAsync(account))
        {
            var (_, html) = await first.GetAsync("/Staff");
            Assert.That(html, Does.Contain("first time your account has been used"));
        }

        var firstSignIn = (await _app.LoadUserAsync(account.Id)).LastSignInAtUtc!.Value;

        using var second = _app.NewBrowser();
        await second.SignInAsync(account, DateTimeOffset.UtcNow.AddSeconds(30));
        var (_, secondHtml) = await second.GetAsync("/Staff");

        Assert.That(secondHtml, Does.Contain($"last used on <strong>{firstSignIn:yyyy-MM-dd HH:mm} UTC</strong>"));
    }

    [Test]
    [Category("REQ-21")]
    public async Task A_wrong_password_and_an_unknown_user_name_get_the_same_message()
    {
        // The message says how to fix the problem without revealing which part was wrong,
        // so it cannot be used to find out which user names exist (SI-11 item 1).
        var account = await _app.CreateAccountAsync(Roles.Investigator);
        using var first = _app.NewBrowser();
        using var second = _app.NewBrowser();

        var (_, wrongPassword) = await first.SubmitPasswordAsync(account.UserName, "Not-The-Passw0rd!");
        var (_, unknownUser) = await second.SubmitPasswordAsync("nobody.here", "Not-The-Passw0rd!");

        string Message(string html) => System.Text.RegularExpressions.Regex.Match(html, "Sign-in failed\\.[^<]*").Value;
        Assert.That(Message(wrongPassword), Does.StartWith("Sign-in failed. Check your user name and password."));
        Assert.That(Message(unknownUser), Is.EqualTo(Message(wrongPassword)));
    }

    [Test]
    [Category("REQ-08")]
    public async Task A_failed_sign_in_does_not_echo_the_password()
    {
        var account = await _app.CreateAccountAsync(Roles.Investigator);
        using var browser = _app.NewBrowser();
        const string wrong = "Wrong-But-Distinctive-91!";

        var (_, html) = await browser.SubmitPasswordAsync(account.UserName, wrong);

        Assert.That(html, Does.Contain("Sign-in failed"));
        Assert.That(html, Does.Not.Contain(wrong));
        Assert.That(html, Does.Match("<input[^>]*type=\"password\"[^>]*name=\"Input.Password\""));
    }

    [Test]
    [Category("REQ-08")]
    public async Task A_failed_MFA_attempt_does_not_echo_the_code_and_the_code_field_is_masked()
    {
        var account = await _app.CreateAccountAsync(Roles.Investigator);
        using var browser = _app.NewBrowser();
        await browser.SubmitPasswordAsync(account.UserName, account.Password);

        var (_, html) = await browser.SubmitCodeAsync("987123");

        Assert.That(html, Does.Not.Contain("987123"));
        Assert.That(html, Does.Match("<input[^>]*type=\"password\"[^>]*name=\"Input.Code\""));
    }

    [Test]
    [Category("REQ-15")]
    public async Task Sign_in_audit_records_capture_the_page_the_source_and_the_outcome()
    {
        var account = await _app.CreateAccountAsync(Roles.Investigator);
        using var browser = _app.NewBrowser();
        await browser.SubmitPasswordAsync(account.UserName, "Wrong-Password-1!");

        await using var db = SqlServerFixture.CreateAdminContext();
        var record = await db.AuditRecords
            .Where(a => a.SubjectId == account.Id && a.EventType == "SignIn.Failed")
            .SingleAsync();

        Assert.Multiple(() =>
        {
            Assert.That(record.Outcome, Is.EqualTo(AuditOutcome.Failure));
            Assert.That(record.Location, Is.EqualTo("/Account/SignIn"));
            Assert.That(record.ActorId, Is.EqualTo(AuditContext.Anonymous), "nobody is signed in yet");
            Assert.That(record.Source, Is.Not.Empty);
            Assert.That(record.OccurredAtUtc, Is.EqualTo(DateTimeOffset.UtcNow).Within(TimeSpan.FromMinutes(1)));
        });
    }

    [Category("REQ-37")]
    [TestCase("My-Secret-Passw0rd!")]
    [TestCase("Abcdefgh-123")]          // valid password whose only symbol is a hyphen
    [TestCase("Abc.defgh.123")]         // valid password whose only symbol is a dot
    [TestCase("lowercase-name\n")]      // trailing newline must not slip past the pattern
    public async Task Text_that_is_not_a_user_name_is_not_recorded(string typed)
    {
        using var browser = _app.NewBrowser();

        await browser.SubmitPasswordAsync(typed, "anything-at-all");

        await using var db = SqlServerFixture.CreateAdminContext();
        // Details are encrypted (REQ-24), so they are checked here, after decryption, not in SQL.
        var texts = await db.AuditRecords.Select(a => new { a.SubjectId, a.Details }).ToListAsync();
        Assert.That(texts, Is.Not.Empty);
        Assert.That(texts.Any(a => a.SubjectId == typed || a.Details?.Contains(typed, StringComparison.OrdinalIgnoreCase) == true), Is.False);
    }

    [Test]
    [Category("REQ-37")]
    public void No_password_that_meets_the_rules_can_match_the_user_name_format()
    {
        // The rules require an uppercase letter; the user name format allows none.
        var options = new Microsoft.AspNetCore.Identity.IdentityOptions();
        Caseline.Web.Accounts.IdentityConfiguration.Configure(options, SqlServerFixture.Settings);
        Assert.That(options.Password.RequireUppercase, Is.True);

        for (var i = 0; i < 200; i++)
        {
            var password = Caseline.Web.Accounts.AccountService.GenerateTemporaryPassword();
            Assert.That(System.Text.RegularExpressions.Regex.IsMatch(password, Caseline.Web.Accounts.ApplicationUser.UserNamePattern), Is.False, password);
        }
    }

    [Test]
    [Category("REQ-37")]
    public async Task Sign_in_audit_records_never_contain_passwords_codes_or_keys()
    {
        var account = await _app.CreateAccountAsync(Roles.Supervisor);
        const string wrongPassword = "Distinctive-Wrong-77!";

        using (var failing = _app.NewBrowser())
        {
            await failing.SubmitPasswordAsync(account.UserName, wrongPassword);
        }

        using var browser = await _app.SignedInBrowserAsync(account);
        using (var wrongCode = _app.NewBrowser())
        {
            await wrongCode.SubmitPasswordAsync(account.UserName, account.Password);
            await wrongCode.SubmitCodeAsync("135792");
        }

        await using var db = SqlServerFixture.CreateAdminContext();
        var records = await db.AuditRecords
            .Where(a => a.SubjectId == account.Id || a.SubjectId == account.UserName)
            .ToListAsync();
        var texts = records.Select(a => a.EventType + "|" + a.Details + "|" + a.SubjectId).ToList();

        Assert.That(texts, Is.Not.Empty);
        Assert.That(texts, Has.None.Contains(wrongPassword));
        Assert.That(texts, Has.None.Contains(account.Password));
        Assert.That(texts, Has.None.Contains("135792"));
        Assert.That(texts, Has.None.Contains(account.Key!));
        Assert.That(texts, Has.None.Contains(account.Key!.ToLowerInvariant()));
    }

    [Test]
    [Category("REQ-35")]
    [Category("REQ-15")]
    public async Task If_the_sign_in_audit_record_cannot_be_written_the_sign_in_does_not_happen()
    {
        using var failing = new CaselineWebFactory
        {
            ExtraServices = services => services.ConfigureDbContext<Caseline.Web.Data.CaselineDbContext>(
                o => o.AddInterceptors(new FailingAuditInterceptor("SignIn.Succeeded"))),
        };
        var account = await failing.CreateAccountAsync(Roles.Investigator);
        using var browser = failing.NewBrowser();
        await browser.SubmitPasswordAsync(account.UserName, account.Password);
        var (_, mfaPage) = await browser.GetAsync("/Account/Mfa");
        var key = System.Text.RegularExpressions.Regex.Match(mfaPage, "<code class=\"setup-key\">([a-z0-9 ]+)</code>")
            .Groups[1].Value.Replace(" ", "").ToUpperInvariant();

        var (mfa, _) = await browser.SubmitCodeAsync(Totp.Code(key, DateTimeOffset.UtcNow));
        var (staff, _) = await browser.GetAsync("/Staff");

        Assert.That(mfa.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError), "the generic error page");
        Assert.That(staff.StatusCode, Is.EqualTo(HttpStatusCode.Redirect), "no session was left behind");
        var user = await failing.LoadUserAsync(account.Id);
        Assert.That(user.LastSignInAtUtc, Is.Null, "the account update rolled back with the audit record");
        Assert.That(user.MfaEnrolled, Is.False);
        await using var db = SqlServerFixture.CreateAdminContext();
        Assert.That(await db.AuditRecords.AnyAsync(a => a.EventType == "SignIn.Succeeded" && a.SubjectId == account.Id), Is.False);
    }
}
