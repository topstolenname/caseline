using Caseline.Domain.Auditing;
using Caseline.Web.Auditing;
using Caseline.Web.Configuration;
using Caseline.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Web.Accounts;

/// <summary>
/// Refusing a sign-in to a disabled or inactive account, the same way at both
/// sign-in steps (password, then MFA). An account can cross the 90-day limit
/// between the two steps, so both must check and both must disable (REQ-13).
/// </summary>
public class SignInRefusals(
    CaselineDbContext db, AuditLog audit, IAuditContextProvider auditContext, SecuritySettings security, TimeProvider clock)
{
    /// <summary>True if the account may not sign in: disabled, or unused for too long.</summary>
    public bool IsRefused(ApplicationUser user) =>
        user.IsDisabled || user.IsInactive(clock.GetUtcNow(), security.InactiveAccountDays);

    /// <summary>
    /// Records a refused sign-in. If the account was refused because it has not
    /// been used for too long and is not disabled yet, it is disabled now, in the
    /// same save as the audit records (REQ-13, REQ-35).
    /// </summary>
    public async Task RecordAsync(ApplicationUser user)
    {
        var now = clock.GetUtcNow();
        if (user.IsDisabled || !user.IsInactive(now, security.InactiveAccountDays))
        {
            await audit.WriteAsync("SignIn.NotAllowed", AuditOutcome.Denied, "User", user.Id, "Account is disabled.");
            return;
        }

        InactiveAccounts.Disable(db, user, auditContext.Current, now, security.InactiveAccountDays);
        db.AuditRecords.Add(audit.Create("SignIn.NotAllowed", AuditOutcome.Denied, "User", user.Id,
            $"Account unused for {security.InactiveAccountDays} days; disabled now."));
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else changed the account first, most likely the daily job
            // disabling it. Record only the refusal.
            db.ChangeTracker.Clear();
            await audit.WriteAsync("SignIn.NotAllowed", AuditOutcome.Denied, "User", user.Id, "Account is disabled.");
        }
    }
}
