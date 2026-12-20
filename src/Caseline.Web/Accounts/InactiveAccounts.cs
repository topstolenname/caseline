using Caseline.Domain.Auditing;
using Caseline.Web.Data;

namespace Caseline.Web.Accounts;

/// <summary>
/// Disables an account that has not been used for the configured number of
/// days (REQ-13, ENT-201 AC-2(3)). Used by the daily
/// <c>disable-inactive-accounts</c> command and by the sign-in page, so an
/// inactive account is disabled the same way whichever finds it first.
/// </summary>
public static class InactiveAccounts
{
    public const string EventType = "Account.DisabledInactive";

    /// <summary>
    /// Marks the account disabled and adds the audit record that says why. The
    /// caller saves both with one <c>SaveChangesAsync</c>, so they are kept or
    /// lost together (REQ-35). The automatic account-change record is added at
    /// save time as for any account change (REQ-12).
    /// </summary>
    public static void Disable(
        CaselineDbContext db, ApplicationUser user, AuditContext context, DateTimeOffset now, int days)
    {
        var lastActive = user.LastActiveAt();
        user.IsDisabled = true;
        // A new security stamp ends any session the account still has.
        user.SecurityStamp = Guid.NewGuid().ToString();
        // A new concurrency stamp makes any edit made from the old copy of the
        // account fail instead of quietly re-enabling it.
        user.ConcurrencyStamp = Guid.NewGuid().ToString();

        db.AuditRecords.Add(AuditRecord.Create(
            EventType, AuditOutcome.Success, context, now, "User", user.Id,
            $"No activity for {days} days or more: last active {lastActive:yyyy-MM-dd}."));
    }
}
