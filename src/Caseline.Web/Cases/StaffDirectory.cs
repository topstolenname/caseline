using Caseline.Domain.Accounts;
using Caseline.Web.Accounts;
using Caseline.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Web.Cases;

/// <summary>Looks up staff display names for case screens, and the investigators a case can be assigned to.</summary>
public class StaffDirectory(CaselineDbContext db)
{
    public async Task<Dictionary<string, string>> DisplayNamesAsync() =>
        await db.Users.ToDictionaryAsync(u => u.Id, u => u.DisplayName);

    /// <summary>Enabled accounts with the Investigator role, by name.</summary>
    public async Task<List<ApplicationUser>> InvestigatorsAsync()
    {
        var roleId = await db.Roles.Where(r => r.Name == Roles.Investigator).Select(r => r.Id).SingleAsync();
        return await db.Users
            .Where(u => !u.IsDisabled && db.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == roleId))
            .OrderBy(u => u.DisplayName)
            .ToListAsync();
    }
}
