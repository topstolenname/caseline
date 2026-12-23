using Caseline.Web.Encryption;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Caseline.Tests.Smoke;

/// <summary>
/// Starts the app in memory for page tests. The connection string points
/// nowhere because these pages do not touch the database.
/// </summary>
public class TestAppFactory : WebApplicationFactory<Program>
{
    private readonly Dictionary<string, string?> _settings = new()
    {
        ["ConnectionStrings:App"] = "Server=not-used;Database=not-used",
        [FieldCipher.KeySetting] = TestKey.Setting,
    };

    public TestAppFactory With(string key, string? value)
    {
        _settings[key] = value;
        return this;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        foreach (var (key, value) in _settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services => services.AddSingleton<IStartupFilter, TestClientAddress>());
    }
}
