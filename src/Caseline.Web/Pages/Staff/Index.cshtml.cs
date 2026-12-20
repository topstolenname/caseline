using Caseline.Domain.Accounts;
using Caseline.Domain.Cases;
using Caseline.Web.Accounts;
using Caseline.Web.Cases;
using Caseline.Web.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Web.Pages.Staff;

/// <summary>
/// Staff home. Shows when the account was last used before this session (REQ-07, IA-2 item 3),
/// and, to case-handling roles only, how many cases are in each status (Open data, REQ-25).
/// Administrators and auditors see no case information at all (REQ-11).
/// </summary>
public class IndexModel(UserManager<ApplicationUser> userManager, CaselineDbContext db) : PageModel
{
    public string DisplayName { get; private set; } = "";

    public string RoleNames { get; private set; } = "";

    public DateTimeOffset? PreviousSignInAtUtc { get; private set; }

    public bool ShowCaseCounts { get; private set; }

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
        ShowCaseCounts = CaseAccess.HandlesCases(User.Roles());
        if (ShowCaseCounts)
        {
            StatusCounts = await db.Cases.GroupBy(c => c.Status).ToDictionaryAsync(g => g.Key, g => g.Count());
        }

        return Page();
    }
}
