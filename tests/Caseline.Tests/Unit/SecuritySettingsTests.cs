using Caseline.Web.Configuration;
using Microsoft.Extensions.Configuration;

namespace Caseline.Tests.Unit;

[TestFixture]
[Category("REQ-36")]
public class SecuritySettingsTests
{
    private static Dictionary<string, string?> ValidValues() => new()
    {
        ["Security:LockoutThreshold"] = "3",
        ["Security:LockoutMinutes"] = "120",
        ["Security:RequireMfa"] = "true",
        ["Security:IdleTimeoutMinutes"] = "15",
        ["Security:AuditRetentionDays"] = "365",
        ["Security:InactiveAccountDays"] = "90",
    };

    private static SecuritySettings Load(Dictionary<string, string?> values) =>
        SecuritySettings.Load(new ConfigurationBuilder().AddInMemoryCollection(values).Build());

    [Test]
    public void Valid_settings_load()
    {
        var settings = Load(ValidValues());

        Assert.Multiple(() =>
        {
            Assert.That(settings.LockoutThreshold, Is.EqualTo(3));
            Assert.That(settings.LockoutMinutes, Is.EqualTo(120));
            Assert.That(settings.RequireMfa, Is.True);
            Assert.That(settings.IdleTimeoutMinutes, Is.EqualTo(15));
            Assert.That(settings.AuditRetentionDays, Is.EqualTo(365));
            Assert.That(settings.InactiveAccountDays, Is.EqualTo(90));
        });
    }

    [TestCase("Security:LockoutThreshold")]
    [TestCase("Security:LockoutMinutes")]
    [TestCase("Security:RequireMfa")]
    [TestCase("Security:IdleTimeoutMinutes")]
    [TestCase("Security:AuditRetentionDays")]
    [TestCase("Security:InactiveAccountDays")]
    public void A_missing_setting_stops_the_app(string key)
    {
        var values = ValidValues();
        values.Remove(key);

        var ex = Assert.Throws<InvalidOperationException>(() => Load(values));
        Assert.That(ex!.Message, Does.Contain(key).And.Contain("missing"));
    }

    [TestCase("Security:LockoutThreshold", "4")]
    [TestCase("Security:LockoutThreshold", "0")]
    [TestCase("Security:LockoutMinutes", "119")]
    [TestCase("Security:RequireMfa", "false")]
    [TestCase("Security:RequireMfa", "yes")]
    [TestCase("Security:IdleTimeoutMinutes", "16")]
    [TestCase("Security:IdleTimeoutMinutes", "15.5")]
    [TestCase("Security:IdleTimeoutMinutes", "-1")]
    public void A_setting_weaker_than_the_requirement_stops_the_app(string key, string value)
    {
        var values = ValidValues();
        values[key] = value;

        var ex = Assert.Throws<InvalidOperationException>(() => Load(values));
        Assert.That(ex!.Message, Does.Contain(key));
    }

    [Test]
    public void Every_problem_is_reported_at_once()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => Load(new Dictionary<string, string?>()));

        Assert.That(ex!.Message.Split('\n').Count(line => line.StartsWith("  - ") && line.EndsWith("is missing.")), Is.EqualTo(6));
    }

    [TestCase("91")]
    [TestCase("0")]
    [TestCase("ninety")]
    [Category("REQ-13")]
    public void An_inactivity_limit_over_90_days_or_not_a_number_stops_the_app(string value)
    {
        var values = ValidValues();
        values["Security:InactiveAccountDays"] = value;

        var ex = Assert.Throws<InvalidOperationException>(() => Load(values));
        Assert.That(ex!.Message, Does.Contain("InactiveAccountDays").And.Contain("from 1 to 90"));
    }

    [Test]
    [Category("REQ-38")]
    public void A_retention_period_below_the_project_minimum_stops_the_app()
    {
        var values = ValidValues();
        values["Security:AuditRetentionDays"] = (SecuritySettings.MinimumAuditRetentionDays - 1).ToString();

        var ex = Assert.Throws<InvalidOperationException>(() => Load(values));
        Assert.That(ex!.Message, Does.Contain("AuditRetentionDays"));
    }
}
