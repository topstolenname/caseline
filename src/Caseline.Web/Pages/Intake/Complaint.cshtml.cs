using Caseline.Domain.Cases;
using Caseline.Domain.Complaints;
using Caseline.Web.Cases;
using Caseline.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Web.Pages.Intake;

/// <summary>
/// Intake reads a complaint, classifies it with a category, and opens a case
/// (REQ-26: "creating"). Intake Specialists only (folder rule in Program.cs).
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ComplaintModel(CaselineDbContext db, CaseWorkflow workflow) : PageModel
{
    public Complaint Complaint { get; private set; } = null!;

    [BindProperty]
    public CaseCategory? Category { get; set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var complaint = await db.Complaints.SingleOrDefaultAsync(c => c.Id == id);
        if (complaint is null)
        {
            return NotFound();
        }

        Complaint = complaint;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        if (ModelState[nameof(Category)]?.Errors.Count > 0 || Category is null || !Enum.IsDefined(Category.Value))
        {
            ModelState.Remove(nameof(Category));
            ModelState.AddModelError(nameof(Category), "Choose a category from the list.");
            return await OnGetAsync(id);
        }

        var result = await workflow.OpenAsync(User, id, Category.Value);
        switch (result.Outcome)
        {
            case WorkflowOutcome.Done:
                return RedirectToPage("/Cases/Details", new { id = result.CaseId });
            case WorkflowOutcome.Refused:
                ModelState.AddModelError("", result.Message!);
                return await OnGetAsync(id);
            case WorkflowOutcome.Forbidden:
                return Forbid();
            default:
                return NotFound();
        }
    }
}
