using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace Caseline.Tests.Smoke;

/// <summary>
/// REQ-21 and REQ-22 middleware is skipped in Development (`dotnet run`).
/// The app must say so at startup rather than leave it to be discovered.
/// </summary>
[TestFixture]
[Category("REQ-21")]
[Category("REQ-22")]
public class EnvironmentWarningTests
{
    [TestCase("Development", true)]
    [TestCase("Production", false)]
    public void Development_startup_warns_that_the_error_page_and_HSTS_are_off(string environment, bool warns)
    {
        var logs = new RecordingLoggerProvider();
        using var factory = new TestAppFactory().WithWebHostBuilder(b => b
            .UseEnvironment(environment)
            .ConfigureLogging(l => l.AddProvider(logs)));

        factory.CreateClient().Dispose();

        Assert.That(logs.Entries.Any(e => e.Level == LogLevel.Warning && e.Message == Program.DevelopmentWarning), Is.EqualTo(warns));
    }

    private sealed class RecordingLoggerProvider : ILoggerProvider
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName) => new Logger(Entries);

        public void Dispose()
        {
        }

        private sealed class Logger(List<(LogLevel, string)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                lock (entries)
                {
                    entries.Add((logLevel, formatter(state, exception)));
                }
            }
        }
    }
}
