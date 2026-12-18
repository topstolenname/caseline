using Caseline.Domain.Accounts;
using Caseline.Web.Accounts;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Caseline.Web.Pages.Staff;

/// <summary>Staff home. Shows when the account was last used before this session (REQ-07, IA-2 item 3).</summary>
public class IndexModel(UserManager<ApplicationUser> userManager) : PageModel
{
    public string DisplayName { get; private set; } = "";

    public string RoleNames { get; private set; } = "";

    public DateTimeOffset? PreviousSignInAtUtc { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        DisplayName = user.DisplayName;
        RoleNames = string.Join(", ", (await userManager.GetRolesAsync(user)).Select(Roles.DisplayName));
        PreviousSignInAtUtc = user.PreviousSignInAtUtc;
        return Page();
    }
}
