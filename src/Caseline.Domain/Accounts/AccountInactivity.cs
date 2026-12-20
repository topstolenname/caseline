namespace Caseline.Domain.Accounts;

/// <summary>
/// REQ-13 (ENT-201 AC-2(3) item 4): an account is disabled once it "has been
/// inactive for 90 days". Inactivity is counted from the most recent of: the
/// account being created, its last sign-in, and an administrator re-enabling
/// it. Without that last one, an administrator could never re-enable an
/// inactive account: it would be disabled again at the next sign-in attempt.
/// </summary>
public static class AccountInactivity
{
    /// <summary>The longest inactivity ENT-201 AC-2(3) allows.</summary>
    public const int MaximumDays = 90;

    public static DateTimeOffset LastActiveAt(
        DateTimeOffset createdAtUtc, DateTimeOffset? lastSignInAtUtc, DateTimeOffset? enabledAtUtc)
    {
        var last = createdAtUtc;
        if (lastSignInAtUtc > last)
        {
            last = lastSignInAtUtc.Value;
        }

        if (enabledAtUtc > last)
        {
            last = enabledAtUtc.Value;
        }

        return last;
    }

    /// <summary>True once <paramref name="days"/> full days have passed since the account was last active.</summary>
    public static bool IsInactive(DateTimeOffset lastActiveAt, DateTimeOffset now, int days) =>
        now - lastActiveAt >= TimeSpan.FromDays(days);
}
