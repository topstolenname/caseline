using Caseline.Domain.Auditing;
using Caseline.Web.Accounts;
using Caseline.Web.Auditing;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Caseline.Web.Pages.Account;

/// <summary>
/// Sign-out is a POST with an anti-forgery token, so a link on another site cannot trigger it.
/// A GET signs nobody out, so it says "signed out" only to someone who has no session.
/// </summary>
public class SignOutModel(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager, AuditLog audit)
    : PageModel
{
    public bool StillSignedIn { get; private set; }

    public void OnGet()
    {
        StillSignedIn = signInManager.IsSignedIn(User);
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var userId = userManager.GetUserId(User);
        if (userId is not null)
        {
            await audit.WriteAsync("SignOut", AuditOutcome.Success, "User", userId);
        }

        await signInManager.SignOutAsync();
        return RedirectToPage();
    }
}
