using System.ComponentModel.DataAnnotations;
using Caseline.Domain.Auditing;
using Caseline.Web.Accounts;
using Caseline.Web.Auditing;
using Caseline.Web.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Caseline.Web.Pages.Account;

/// <summary>
/// Step 2 of 2: the authenticator code (REQ-02). On a user's first sign-in this
/// page also shows the setup key for their authenticator app. A wrong code
/// counts towards lockout like a wrong password (REQ-03).
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class MfaModel(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    AuditLog audit,
    CaselineDbContext db,
    TimeProvider clock,
    SignInRefusals refusals) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool Enrolling { get; private set; }

    public string FormattedKey { get; private set; } = "";

    public string SetupUri { get; private set; } = "";

    public string? ErrorMessage { get; private set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Enter the 6-digit code.")]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "The code is 6 digits.")]
        public string Code { get; set; } = "";
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await signInManager.GetTwoFactorAuthenticationUserAsync();
        if (user is null)
        {
            return RedirectToPage("SignIn", new { expired = true });
        }

        if (refusals.IsRefused(user))
        {
            return await RefuseDisabledAsync(user);
        }

        await PrepareAsync(user);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await signInManager.GetTwoFactorAuthenticationUserAsync();
        if (user is null)
        {
            return RedirectToPage("SignIn", new { expired = true });
        }

        // An account disabled between the two sign-in steps, or one that has just
        // passed the 90-day limit (REQ-13), stops here: no setup key, no code check.
        if (refusals.IsRefused(user))
        {
            return await RefuseDisabledAsync(user);
        }

        await PrepareAsync(user);
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await signInManager.TwoFactorAuthenticatorSignInAsync(Input.Code, isPersistent: false, rememberClient: false);

        if (result.Succeeded)
        {
            return await CompleteSignInAsync(user);
        }

        if (result.IsLockedOut)
        {
            await audit.WriteAsync("SignIn.LockedOut", AuditOutcome.Denied, "User", user.Id, "Locked after a wrong MFA code.");
            await signInManager.SignOutAsync();
            return RedirectToPage("SignIn");
        }

        if (result.IsNotAllowed)
        {
            return await RefuseDisabledAsync(user);
        }

        await audit.WriteAsync("SignIn.MfaFailed", AuditOutcome.Failure, "User", user.Id, "Wrong MFA code.");
        ErrorMessage = "That code did not match. Wait for a new code in your app and try again.";
        return Page();
    }

    /// <summary>
    /// Records the sign-in. The SignIn.Succeeded audit record is added to the
    /// database context before <c>UpdateAsync</c>, so it is saved in the same
    /// transaction as the account's new "last used" time (REQ-35). Identity has
    /// already issued the session cookie, which cannot be part of a transaction,
    /// so if the save fails the user is signed out again before the error is
    /// shown: no session is left behind without its audit record.
    /// </summary>
    private async Task<IActionResult> CompleteSignInAsync(ApplicationUser user)
    {
        var firstEnrolment = !user.MfaEnrolled;
        user.MfaEnrolled = true;
        user.PreviousSignInAtUtc = user.LastSignInAtUtc;
        user.LastSignInAtUtc = clock.GetUtcNow();
        db.AuditRecords.Add(audit.Create("SignIn.Succeeded", AuditOutcome.Success, "User", user.Id,
            firstEnrolment ? "Authenticator app enrolled." : null));

        IdentityResult saved;
        try
        {
            saved = await userManager.UpdateAsync(user);
        }
        catch
        {
            await signInManager.SignOutAsync();
            throw;
        }

        if (!saved.Succeeded)
        {
            // The account changed under us (for example, it was disabled a moment ago). Nothing was saved.
            await signInManager.SignOutAsync();
            throw new InvalidOperationException("The sign-in could not be recorded, so it was not completed.");
        }

        return LocalRedirect("/Staff");
    }

    private async Task<IActionResult> RefuseDisabledAsync(ApplicationUser user)
    {
        await refusals.RecordAsync(user);
        await signInManager.SignOutAsync();
        return RedirectToPage("SignIn");
    }

    private async Task PrepareAsync(ApplicationUser user)
    {
        Enrolling = !user.MfaEnrolled;
        if (!Enrolling)
        {
            return;
        }

        var key = await userManager.GetAuthenticatorKeyAsync(user) ?? "";
        FormattedKey = string.Join(" ", key.Chunk(4).Select(c => new string(c))).ToLowerInvariant();
        SetupUri = $"otpauth://totp/{Uri.EscapeDataString("Caseline:" + user.UserName)}" +
                   $"?secret={key}&issuer=Caseline&digits=6";
    }
}
