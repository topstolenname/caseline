using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Caseline.Domain.Auditing;
using Caseline.Web.Accounts;
using Caseline.Web.Auditing;
using Caseline.Web.Configuration;
using Caseline.Web.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Web.Pages.Account;

/// <summary>
/// Step 1 of 2: user name and password. Every outcome is audited (REQ-15), but
/// the password itself never is (REQ-37). Users always see the same message
/// whatever went wrong, so the page does not reveal which user names exist.
/// </summary>
public class SignInModel(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    AuditLog audit,
    SecuritySettings security,
    CaselineDbContext db,
    IAuditContextProvider auditContext,
    TimeProvider clock) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ErrorMessage { get; private set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Enter your user name.")]
        [StringLength(64, ErrorMessage = "User names are at most 64 characters.")]
        public string UserName { get; set; } = "";

        [Required(ErrorMessage = "Enter your password.")]
        [StringLength(128, ErrorMessage = "Passwords are at most 128 characters.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = "";
    }

    public void OnGet(bool expired = false)
    {
        if (expired)
        {
            ErrorMessage = "Your sign-in step expired. Please sign in again.";
        }
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await userManager.FindByNameAsync(Input.UserName);
        if (user is null)
        {
            // Record what was typed only if it has the exact user name format, which no valid
            // password can have, so a password typed into the wrong box is never recorded (REQ-37, D-017).
            var typed = Regex.IsMatch(Input.UserName, ApplicationUser.UserNamePattern)
                ? Input.UserName
                : "(not a valid user name)";
            await audit.WriteAsync("SignIn.Failed", AuditOutcome.Failure, "UserName", typed, "Unknown user name.");
            return Failed();
        }

        var result = await signInManager.PasswordSignInAsync(user, Input.Password, isPersistent: false, lockoutOnFailure: true);

        if (result.RequiresTwoFactor)
        {
            await audit.WriteAsync("SignIn.PasswordAccepted", AuditOutcome.Success, "User", user.Id, "Waiting for MFA.");
            return RedirectToPage("Mfa");
        }

        if (result.IsLockedOut)
        {
            await audit.WriteAsync("SignIn.LockedOut", AuditOutcome.Denied, "User", user.Id, "Account is locked.");
            return Failed();
        }

        if (result.IsNotAllowed)
        {
            await RefuseAsync(user);
            return Failed();
        }

        if (result.Succeeded)
        {
            // Every account is created with MFA on, so this should never happen.
            // If it does, fail closed: no session without a second factor (REQ-02).
            await signInManager.SignOutAsync();
            await audit.WriteAsync("SignIn.Refused", AuditOutcome.Denied, "User", user.Id, "Account has no second factor.");
            return Failed();
        }

        await audit.WriteAsync("SignIn.Failed", AuditOutcome.Failure, "User", user.Id, "Wrong password.");
        return Failed();
    }

    /// <summary>
    /// Records a refused sign-in. If the account was refused because it has not
    /// been used for too long and the daily job has not disabled it yet, it is
    /// disabled now, in the same save as the audit records (REQ-13, REQ-35).
    /// The user sees the same message either way.
    /// </summary>
    private async Task RefuseAsync(ApplicationUser user)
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

    private PageResult Failed()
    {
        ErrorMessage =
            $"Sign-in failed. Check your user name and password. After {security.LockoutThreshold} failed attempts " +
            $"an account is locked for {security.LockoutMinutes} minutes, or until an administrator unlocks it.";
        return Page();
    }
}
