namespace Caseline.Tests.Integration.Web;

/// <summary>A clock that tests can move forward, for session timeout tests.</summary>
public sealed class TestClock : TimeProvider
{
    private DateTimeOffset _now = DateTimeOffset.UtcNow;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
