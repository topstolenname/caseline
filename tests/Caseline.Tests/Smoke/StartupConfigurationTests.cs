using Caseline.Web.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Caseline.Tests.Smoke;

/// <summary>REQ-36: the real app refuses to start when a security setting is invalid.</summary>
[TestFixture]
[Category("REQ-36")]
public class StartupConfigurationTests
{
    [Test]
    public void The_app_starts_with_the_shipped_settings()
    {
        using var factory = new TestAppFactory();

        Assert.DoesNotThrow(() => factory.CreateClient().Dispose());
    }

    [Test]
    public void The_app_refuses_to_start_when_a_security_setting_is_weakened()
    {
        using var factory = new TestAppFactory().With("Security:LockoutMinutes", "5");

        var ex = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.That(ex!.Message, Does.Contain("Security:LockoutMinutes"));
    }

    [Test]
    public void The_app_refuses_to_start_without_a_database_connection_string()
    {
        using var factory = new TestAppFactory().With("ConnectionStrings:App", "");

        var ex = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.That(ex!.Message, Does.Contain("ConnectionStrings:App"));
    }

    [Test]
    public void The_app_can_create_its_database_context()
    {
        using var factory = new TestAppFactory();
        using var scope = factory.Services.CreateScope();

        Assert.DoesNotThrow(() => scope.ServiceProvider.GetRequiredService<CaselineDbContext>());
    }
}
