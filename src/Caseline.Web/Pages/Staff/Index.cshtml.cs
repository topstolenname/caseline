using Caseline.Domain.Accounts;
using Caseline.Domain.Cases;
using Caseline.Web.Accounts;
using Caseline.Web.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Web.Pages.Staff;

/// <summary>
/// Staff home. Shows when the account was last used before this session (REQ-07, IA-2 item 3),
/// and how many cases are in each status, which is Open data (REQ-25).
/// </summary>
public class IndexModel(UserManager<ApplicationUser> userManager, CaselineDbContext db) : PageModel
{
    public string DisplayName { get; private set; } = "";

    public string RoleNames { get; private set; } = "";

    public DateTimeOffset? PreviousSignInAtUtc { get; private set; }

    public Dictionary<CaseStatus, int> StatusCounts { get; private set; } = [];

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
        StatusCounts = await db.Cases.GroupBy(c => c.Status).ToDictionaryAsync(g => g.Key, g => g.Count());
        return Page();
    }
}
