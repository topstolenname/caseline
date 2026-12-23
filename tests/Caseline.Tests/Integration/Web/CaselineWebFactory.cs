using Caseline.Domain.Accounts;
using Caseline.Web.Accounts;
using Caseline.Web.Encryption;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Caseline.Tests.Integration.Web;

/// <summary>
/// The real app, in memory, running as in production (Production environment,
/// HTTPS, restricted database login) against the test SQL Server.
/// </summary>
public sealed class CaselineWebFactory : WebApplicationFactory<Program>
{
    public const string Password = "Test-Passw0rd-Only!";

    public TestClock Clock { get; } = new();

    /// <summary>All tests share one client address, so the public form's limit is raised unless a test lowers it.</summary>
    public int ComplaintSubmissionLimit { get; init; } = 1000;

    /// <summary>
    /// The in-memory test server gives requests no client address. Unless this is
    /// set, every request gets 192.0.2.1 (a documentation address), as Kestrel
    /// would give a real one.
    /// </summary>
    public bool NoClientAddress { get; init; }

    /// <summary>The database login the app uses; a test can swap in one with fewer rights.</summary>
    public string AppConnectionString { get; init; } = SqlServerFixture.AppConnectionString;

    /// <summary>Extra service changes for one test, such as a database interceptor that simulates a failure.</summary>
    public Action<IServiceCollection>? ExtraServices { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("ConnectionStrings:App", AppConnectionString);
        builder.UseSetting(FieldCipher.KeySetting, TestKey.Setting);
        builder.UseSetting("https_port", "443");
        builder.UseSetting("PublicForm:SubmissionsPerTenMinutes", ComplaintSubmissionLimit.ToString());
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            if (!NoClientAddress)
            {
                services.AddSingleton<IStartupFilter, TestClientAddress>();
            }

            ExtraServices?.Invoke(services);
        });
    }

    /// <summary>A browser-like client on https://localhost that keeps cookies and does not follow redirects.</summary>
    public StaffBrowser NewBrowser() => new(CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
    }));

    /// <summary>Creates a synthetic account with a unique user name.</summary>
    public async Task<TestAccount> CreateAccountAsync(string role, UserType type = UserType.Employee)
    {
        var userName = $"t{Guid.NewGuid().ToString("N")[..10]}";
        using var scope = Services.CreateScope();
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();
        var result = await accounts.CreateAsync(userName, "Test Person", type, role, Password);
        Assert.That(result.Succeeded, Is.True, string.Join(" ", result.Errors.Select(e => e.Description)));

        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByNameAsync(userName);
        return new TestAccount(user!.Id, userName, Password);
    }

    public async Task<ApplicationUser> LoadUserAsync(string id)
    {
        using var scope = Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return (await users.FindByIdAsync(id))!;
    }

    /// <summary>Signs a new browser in all the way (password, then MFA, enrolling on first use).</summary>
    public async Task<StaffBrowser> SignedInBrowserAsync(TestAccount account)
    {
        var browser = NewBrowser();
        await browser.SignInAsync(account);
        return browser;
    }
}

public sealed record TestAccount(string Id, string UserName, string Password)
{
    /// <summary>The authenticator key, captured from the enrolment page at first sign-in.</summary>
    public string? Key { get; set; }
}
