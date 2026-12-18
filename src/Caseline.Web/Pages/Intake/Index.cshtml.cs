using Caseline.Domain.Complaints;
using Caseline.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Web.Pages.Intake;

/// <summary>Complaints waiting for intake review. Intake Specialists only (folder rule in Program.cs).</summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class IndexModel(CaselineDbContext db) : PageModel
{
    public List<Row> Waiting { get; private set; } = [];

    public record Row(int Id, string ReferenceNumber, DateTimeOffset SubmittedAtUtc, ComplaintSubjectType SubjectType, string SubjectName);

    public async Task OnGetAsync()
    {
        // Only Internal fields are listed here; the complainant's details and narrative are on the complaint page.
        Waiting = await db.Complaints
            .Where(c => c.Status == ComplaintStatus.Received)
            .OrderBy(c => c.SubmittedAtUtc)
            .Select(c => new Row(c.Id, c.ReferenceNumber, c.SubmittedAtUtc, c.SubjectType, c.SubjectName))
            .ToListAsync();
    }
}
