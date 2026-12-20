using Caseline.Domain.Accounts;
using Caseline.Domain.Auditing;
using Caseline.Web.Accounts;
using Caseline.Web.Auditing;
using Caseline.Web.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Web.Pages.Admin.Users;

/// <summary>
/// Account list for administrators (the folder is restricted to the
/// Administrator role in Program.cs). Unlock, disable and enable are privileged
/// functions, so each one is audited (REQ-19), and the account change itself is
/// audited automatically (REQ-12). An administrator cannot use them on their own
/// account, so a locked-out administrator needs another administrator (AC-7 item 3).
/// </summary>
public class IndexModel(
    UserManager<ApplicationUser> userManager, AuditLog audit, TimeProvider clock, CaselineDbContext db) : PageModel
{
    public List<Row> Rows { get; } = [];

    [TempData]
    public string? Message { get; set; }

    public record Row(
        string Id, string UserName, string DisplayName, UserType UserType, string Role,
        bool IsLockedOut, bool IsDisabled, bool IsSelf, DateTimeOffset? LastSignInAtUtc)
    {
        public string Status => IsDisabled ? "Disabled" : IsLockedOut ? "Locked" : "Active";
    }

    public async Task OnGetAsync()
    {
        var selfId = userManager.GetUserId(User);
        var now = clock.GetUtcNow();
        var users = await userManager.Users.OrderBy(u => u.UserName).ToListAsync();
        foreach (var user in users)
        {
            var role = (await userManager.GetRolesAsync(user)).FirstOrDefault() ?? "(none)";
            Rows.Add(new Row(user.Id, user.UserName ?? "", user.DisplayName, user.UserType, Roles.DisplayName(role),
                user.LockoutEnd > now, user.IsDisabled, user.Id == selfId, user.LastSignInAtUtc));
        }
    }

    public Task<IActionResult> OnPostUnlockAsync(string id) => ActAsync(id, "Admin.AccountUnlocked", "unlocked", async user =>
    {
        var result = await userManager.SetLockoutEndDateAsync(user, null);
        return result.Succeeded ? await userManager.ResetAccessFailedCountAsync(user) : result;
    });

    public Task<IActionResult> OnPostDisableAsync(string id) => ActAsync(id, "Admin.AccountDisabled", "disabled", async user =>
    {
        user.IsDisabled = true;
        var result = await userManager.UpdateAsync(user);
        // Changing the security stamp ends the user's open sessions within a minute.
        return result.Succeeded ? await userManager.UpdateSecurityStampAsync(user) : result;
    });

    public Task<IActionResult> OnPostEnableAsync(string id) => ActAsync(id, "Admin.AccountEnabled", "enabled", async user =>
    {
        user.IsDisabled = false;
        // Restarts the 90-day inactivity count, or the account would be disabled
        // again at its next sign-in attempt (REQ-13).
        user.EnabledAtUtc = clock.GetUtcNow();
        return await userManager.UpdateAsync(user);
    });

    private async Task<IActionResult> ActAsync(
        string id, string eventType, string pastTense, Func<ApplicationUser, Task<IdentityResult>> action)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        if (user.Id == userManager.GetUserId(User))
        {
            await audit.WriteAsync(eventType, AuditOutcome.Denied, "User", user.Id, "Administrators cannot change their own account.");
            return Forbid();
        }

        // The account change (with its automatic audit record) and the administrator's
        // audit record are saved together. If a step fails, the steps already
        // done are rolled back and only the failure is recorded.
        IdentityResult result;
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            var outcome = await action(user);
            if (outcome.Succeeded)
            {
                await audit.WriteAsync(eventType, AuditOutcome.Success, "User", user.Id);
                await transaction.CommitAsync();
            }
            else
            {
                await transaction.RollbackAsync();
            }

            result = outcome;
        }

        if (!result.Succeeded)
        {
            db.ChangeTracker.Clear();
            await audit.WriteAsync(eventType, AuditOutcome.Failure, "User", user.Id);
        }

        Message = result.Succeeded
            ? $"Account {user.UserName} {pastTense}."
            : $"Account {user.UserName} could not be {pastTense}. Try again.";
        return RedirectToPage();
    }
}
