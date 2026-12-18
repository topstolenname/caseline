using Caseline.Domain.Accounts;
using Caseline.Domain.Cases;
using Caseline.Web.Cases;
using Caseline.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Web.Pages.Cases;

/// <summary>
/// The cases this user may see (REQ-09): all of them for intake and
/// supervisors, only their assigned cases for investigators.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class IndexModel(CaselineDbContext db, StaffDirectory staff) : PageModel
{
    public List<Row> Visible { get; private set; } = [];

    public Dictionary<string, string> Names { get; private set; } = [];

    public record Row(int Id, string ReferenceNumber, CaseStatus Status, CaseCategory Category, CaseUnit? Unit,
        string? AssignedInvestigatorId, DateTimeOffset CreatedAtUtc);

    public async Task OnGetAsync()
    {
        var roles = User.Roles();
        var userId = User.Id();
        var seeAll = roles.Contains(Roles.Supervisor) || roles.Contains(Roles.IntakeSpecialist);

        Visible = await db.Cases
            .Where(c => seeAll || c.AssignedInvestigatorId == userId)
            .OrderBy(c => c.Status == CaseStatus.Closed).ThenByDescending(c => c.CreatedAtUtc)
            .Select(c => new Row(c.Id, c.ReferenceNumber, c.Status, c.Category, c.Unit, c.AssignedInvestigatorId, c.CreatedAtUtc))
            .ToListAsync();
        Names = await staff.DisplayNamesAsync();
    }
}
