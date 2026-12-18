using Caseline.Domain.Accounts;
using Microsoft.AspNetCore.Identity;

namespace Caseline.Web.Accounts;

/// <summary>
/// Synthetic staff accounts for a local demonstration (REQ-34). Created only
/// when the deployment sets Demo:SeedAccounts=true and Demo:Password, and only
/// if no staff accounts exist yet.
/// </summary>
public static class DemoAccounts
{
    public static readonly IReadOnlyList<(string UserName, string DisplayName, UserType Type, string Role)> All =
    [
        ("intake.demo", "Ida Intake (demo)", UserType.Employee, Roles.IntakeSpecialist),
        ("investigator.demo", "Ivan Investigator (demo)", UserType.Employee, Roles.Investigator),
        ("investigator2.demo", "Isla Investigator (demo)", UserType.Contractor, Roles.Investigator),
        ("supervisor.demo", "Sam Supervisor (demo)", UserType.Employee, Roles.Supervisor),
        ("admin.demo", "Ada Administrator (demo)", UserType.Employee, Roles.Administrator),
        ("auditor.demo", "Aud Auditor (demo)", UserType.Vendor, Roles.Auditor),
    ];

    public static async Task<int> SeedAsync(UserManager<ApplicationUser> userManager, AccountService accounts, string password)
    {
        if (userManager.Users.Any())
        {
            return 0;
        }

        foreach (var (userName, displayName, type, role) in All)
        {
            var result = await accounts.CreateAsync(userName, displayName, type, role, password);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not create demo account {userName}: {string.Join(" ", result.Errors.Select(e => e.Description))}");
            }
        }

        return All.Count;
    }
}
