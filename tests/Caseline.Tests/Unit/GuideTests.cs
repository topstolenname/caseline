using System.Text.RegularExpressions;
using Caseline.Domain.Accounts;
using Caseline.Domain.Classification;
using Caseline.Web.Data;
using Microsoft.Extensions.Configuration;

namespace Caseline.Tests.Unit;

/// <summary>
/// REQ-32 (SA-5): the guides exist and keep up with the code. Adding a setting, a
/// command, a secret or a role without documenting it fails here.
/// </summary>
[TestFixture]
[Category("REQ-32")]
public partial class GuideTests
{
    private const string AdminGuide = "docs/admin-guide.md";
    private const string UserGuide = "docs/user-guide.md";

    private static Dictionary<string, string> ShippedSettings() => new ConfigurationBuilder()
        .AddJsonFile(Path.Combine(Repository.Root, "src/Caseline.Web/appsettings.json")).Build()
        .GetSection("Security").GetChildren().ToDictionary(s => s.Key, s => s.Value!);

    [Test]
    public void The_admin_guide_gives_every_security_setting_with_its_shipped_value()
    {
        var guide = Repository.Read(AdminGuide);
        var settings = ShippedSettings();

        Assert.That(settings, Is.Not.Empty);
        Assert.Multiple(() =>
        {
            foreach (var (name, value) in settings)
            {
                Assert.That(guide, Does.Match($@"\| `{name}` \| {value}\b"), name);
            }
        });
    }

    [Test]
    public void The_admin_guide_covers_every_command_and_every_secret()
    {
        var guide = Repository.Read(AdminGuide);
        var commands = new[] { DatabaseCommands.SetupCommand, DatabaseCommands.DisableInactiveCommand, DatabaseCommands.PruneCommand };
        var secrets = Secret().Matches(Repository.Read("compose.yaml")).Select(m => m.Groups[1].Value).Distinct().ToList();

        Assert.That(secrets, Has.Count.GreaterThanOrEqualTo(5));
        Assert.Multiple(() =>
        {
            foreach (var name in commands.Concat(secrets))
            {
                Assert.That(guide, Does.Contain($"| `{name}` |"), name);
            }
        });
    }

    [Test]
    public void The_user_guide_covers_every_role_and_label_and_quotes_the_real_limits()
    {
        var guide = Whitespace().Replace(Repository.Read(UserGuide), " "); // ignore where lines wrap
        var settings = ShippedSettings();

        Assert.Multiple(() =>
        {
            foreach (var name in Roles.All.Select(Roles.DisplayName).Concat(Enum.GetNames<DataClassification>()))
            {
                Assert.That(guide, Does.Contain($"| {name} |"), name);
            }

            Assert.That(guide, Does.Contain($"after {settings["IdleTimeoutMinutes"]} minutes without activity"));
            Assert.That(guide, Does.Contain($"After {settings["LockoutThreshold"]} failed passwords or codes"));
            Assert.That(guide, Does.Contain($"locked for {settings["LockoutMinutes"]} minutes"));
            Assert.That(guide, Does.Contain($"disabled after {settings["InactiveAccountDays"]} days"));
        });
    }

    [TestCase(AdminGuide)]
    [TestCase(UserGuide)]
    public void Links_to_other_files_work(string path)
    {
        var folder = Path.GetDirectoryName(Path.Combine(Repository.Root, path))!;
        var links = Link().Matches(Repository.Read(path)).Select(m => m.Groups[1].Value).ToList();

        Assert.That(links, Is.Not.Empty);
        Assert.That(links.Where(l => !File.Exists(Path.Combine(folder, l))), Is.Empty);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    /// <summary>A value compose reads from .env.</summary>
    [GeneratedRegex(@"\$\{([A-Z_]+)")]
    private static partial Regex Secret();

    /// <summary>The file part of a relative Markdown link.</summary>
    [GeneratedRegex(@"\]\((?!https?:)([^)#]+)")]
    private static partial Regex Link();
}
