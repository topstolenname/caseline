using Caseline.Domain.Auditing;

namespace Caseline.Tests.Integration;

/// <summary>Synthetic values for integration tests (REQ-34).</summary>
internal static class TestData
{
    private static int _next;

    public static readonly AuditContext Context = new("test-user", "/tests", "192.0.2.1");

    /// <summary>A unique, obviously fake case reference number.</summary>
    public static string NewReference() => $"TEST-{Interlocked.Increment(ref _next):D4}-{Guid.NewGuid().ToString("N")[..6]}";
}
