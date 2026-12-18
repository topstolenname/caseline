using System.ComponentModel.DataAnnotations;
using Caseline.Domain.Auditing;
using Caseline.Web.Accounts;
using Caseline.Web.Auditing;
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
    TimeProvider clock) : PageModel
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

        if (user.IsDisabled)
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

        // An account disabled between the two sign-in steps stops here: no setup key, no code check.
        if (user.IsDisabled)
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
            var firstEnrolment = !user.MfaEnrolled;
            user.MfaEnrolled = true;
            user.PreviousSignInAtUtc = user.LastSignInAtUtc;
            user.LastSignInAtUtc = clock.GetUtcNow();
            await userManager.UpdateAsync(user);

            await audit.WriteAsync("SignIn.Succeeded", AuditOutcome.Success, "User", user.Id,
                firstEnrolment ? "Authenticator app enrolled." : null);
            return LocalRedirect("/Staff");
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

    private async Task<IActionResult> RefuseDisabledAsync(ApplicationUser user)
    {
        await audit.WriteAsync("SignIn.NotAllowed", AuditOutcome.Denied, "User", user.Id, "Account is disabled.");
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
