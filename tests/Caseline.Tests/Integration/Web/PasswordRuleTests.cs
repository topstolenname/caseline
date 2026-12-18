using Caseline.Domain.Accounts;
using Caseline.Web.Accounts;
using Microsoft.Extensions.DependencyInjection;

namespace Caseline.Tests.Integration.Web;

/// <summary>
/// IA-5 password rules. The values are this project's choice, because COT-156
/// has not been reviewed (D-018).
/// </summary>
[TestFixture]
[Category("IA-5")]
public class PasswordRuleTests
{
    private CaselineWebFactory _app = null!;

    [OneTimeSetUp]
    public void Start() => _app = new CaselineWebFactory();

    [OneTimeTearDown]
    public void Stop() => _app.Dispose();

    [TestCase("Short-1!a", "PasswordTooShort")]
    [TestCase("no-uppercase-123!", "PasswordRequiresUpper")]
    [TestCase("NO-LOWERCASE-123!", "PasswordRequiresLower")]
    [TestCase("No-Digits-Here-!", "PasswordRequiresDigit")]
    [TestCase("NoSymbolsHere123", "PasswordRequiresNonAlphanumeric")]
    public async Task A_password_that_breaks_a_rule_is_refused(string password, string expectedError)
    {
        using var scope = _app.Services.CreateScope();
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();

        var result = await accounts.CreateAsync($"p{Guid.NewGuid().ToString("N")[..10]}", "Test Person",
            UserType.Employee, Roles.Investigator, password);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.Select(e => e.Code), Does.Contain(expectedError));
    }

    [Test]
    public async Task Generated_temporary_passwords_always_meet_the_rules()
    {
        using var scope = _app.Services.CreateScope();
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();

        for (var i = 0; i < 5; i++)
        {
            var result = await accounts.CreateAsync($"g{Guid.NewGuid().ToString("N")[..10]}", "Test Person",
                UserType.Employee, Roles.Investigator, AccountService.GenerateTemporaryPassword());
            Assert.That(result.Succeeded, Is.True, string.Join(" ", result.Errors.Select(e => e.Code)));
        }
    }
}
