using Caseline.Domain.Accounts;
using Caseline.Domain.Auditing;
using Caseline.Domain.Cases;
using Caseline.Web.Accounts;
using Caseline.Web.Auditing;
using Caseline.Web.Cases;
using Caseline.Web.Validation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.ComponentModel.DataAnnotations;

namespace Caseline.Web.Pages.Cases;

/// <summary>
/// One case: its complaint, history and notes, and the actions this user may
/// take now. Every action is a separate POST handler that goes through
/// <see cref="CaseWorkflow"/>, which checks the role on the server (REQ-09)
/// before the case checks its own rules (REQ-10, REQ-26).
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class DetailsModel(CaseWorkflow workflow, StaffDirectory staff, AuditLog audit) : PageModel
{
    public Case Case { get; private set; } = null!;

    public Dictionary<string, string> Names { get; private set; } = [];

    public List<ApplicationUser> Investigators { get; private set; } = [];

    public bool CanRoute { get; private set; }

    public bool CanAssign { get; private set; }

    public bool CanWork { get; private set; }

    public bool CanReadNotes { get; private set; }

    public bool CanAddNote { get; private set; }

    public bool CanDecideClosure { get; private set; }

    [TempData]
    public string? Message { get; set; }

    /// <summary>The version of the case the user was looking at (base64), sent back with every action.</summary>
    [BindProperty]
    public string? Version { get; set; }

    [BindProperty]
    public CaseUnit? Unit { get; set; }

    [BindProperty]
    public string? InvestigatorId { get; set; }

    [BindProperty]
    public CaseDisposition? Disposition { get; set; }

    [BindProperty]
    [StringLength(CaseNote.TextMaxLength, ErrorMessage = "A note can be at most 4,000 characters.")]
    [PlainText(AllowLineBreaks = true)]
    public string? NoteText { get; set; }

    public string Name(string? userId) => userId is null ? "" : Names.GetValueOrDefault(userId, "Unknown user");

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var found = await workflow.FindAsync(id);
        if (found is null)
        {
            return NotFound();
        }

        if (!CaseAccess.CanView(User.Roles(), User.Id(), found))
        {
            await audit.WriteAsync("Case.View", AuditOutcome.Denied, "Case", found.ReferenceNumber, "Role may not see this case.");
            return Forbid();
        }

        await PrepareAsync(found);
        return Page();
    }

    public Task<IActionResult> OnPostRouteAsync(int id) =>
        RunAsync(id, CaseEventKind.Routed, (roles, _, _) => CaseAccess.CanOpenAndRoute(roles),
            (c, user, now) => c.Route(Required(Unit, "Choose a unit from the list."), user, now));

    public async Task<IActionResult> OnPostAssignAsync(int id)
    {
        var investigators = await staff.InvestigatorsAsync();
        var chosen = investigators.SingleOrDefault(i => i.Id == InvestigatorId);
        return await RunAsync(id, CaseEventKind.Assigned, (roles, _, _) => CaseAccess.CanAssign(roles),
            (c, user, now) => c.Assign(
                chosen?.Id ?? throw new CaseRuleException("Choose an investigator from the list."),
                chosen.DisplayName, user, now));
    }

    public Task<IActionResult> OnPostStartReviewAsync(int id) =>
        RunAsync(id, CaseEventKind.ReviewStarted, CaseAccess.CanWork, (c, user, now) => c.StartReview(user, now));

    public Task<IActionResult> OnPostRequestResponseAsync(int id) =>
        RunAsync(id, CaseEventKind.ResponseRequested, CaseAccess.CanWork, (c, user, now) => c.RequestResponse(user, now));

    public Task<IActionResult> OnPostRecordResponseAsync(int id) =>
        RunAsync(id, CaseEventKind.ResponseRecorded, CaseAccess.CanWork, (c, user, now) => c.RecordResponse(user, now));

    public Task<IActionResult> OnPostProposeClosureAsync(int id) =>
        RunAsync(id, CaseEventKind.ClosureProposed, CaseAccess.CanWork,
            (c, user, now) => c.ProposeClosure(Required(Disposition, "Choose a disposition from the list."), user, now));

    public Task<IActionResult> OnPostApproveClosureAsync(int id) =>
        RunAsync(id, CaseEventKind.Closed, (roles, _, _) => CaseAccess.CanDecideClosure(roles),
            (c, user, now) => c.ApproveClosure(user, now));

    public Task<IActionResult> OnPostReturnAsync(int id) =>
        RunAsync(id, CaseEventKind.ClosureReturned, (roles, _, _) => CaseAccess.CanDecideClosure(roles),
            (c, user, now) => c.ReturnForMoreWork(user, now));

    public Task<IActionResult> OnPostAddNoteAsync(int id) =>
        RunAsync(id, CaseEventKind.NoteAdded, CaseAccess.CanAddNote, (c, user, now) =>
        {
            // REQ-20: control characters or over-long text. Checked here, after the role check,
            // so a caller who may not add notes is refused (and audited) whatever they send.
            if (ModelState[nameof(NoteText)]?.Errors.FirstOrDefault() is { } noteError)
            {
                throw new CaseRuleException(noteError.ErrorMessage);
            }

            c.AddNote(NoteText ?? "", user, User.IsInRole(Roles.Supervisor), now);
        });

    private async Task<IActionResult> RunAsync(
        int id, CaseEventKind action, Func<IReadOnlyCollection<string>, string, Case, bool> allowed, Action<Case, string, DateTimeOffset> change)
    {
        // Input is checked inside each action, after CaseWorkflow's role check (REQ-09 before REQ-20).
        // A unit or disposition that is not in the list binds as empty, and the action refuses it.
        var result = await workflow.ChangeAsync(User, id, DecodeVersion(), action, allowed, change);
        switch (result.Outcome)
        {
            case WorkflowOutcome.Done:
                Message = "Saved.";
                return RedirectToPage(new { id });
            case WorkflowOutcome.Refused:
                Message = result.Message;
                return RedirectToPage(new { id });
            case WorkflowOutcome.Forbidden:
                return Forbid();
            default:
                return NotFound();
        }
    }

    /// <summary>REQ-20: an enum value that is missing or not in the list is refused with a message saying what to do.</summary>
    private static T Required<T>(T? value, string message) where T : struct, Enum =>
        value is { } v && Enum.IsDefined(v) ? v : throw new CaseRuleException(message);

    private byte[]? DecodeVersion()
    {
        try
        {
            return Version is null ? null : Convert.FromBase64String(Version);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private async Task PrepareAsync(Case found)
    {
        var roles = User.Roles();
        var userId = User.Id();
        Case = found;
        Version = Convert.ToBase64String(found.RowVersion);
        Names = await staff.DisplayNamesAsync();
        CanRoute = CaseAccess.CanOpenAndRoute(roles) && found.Status == CaseStatus.New;
        CanAssign = CaseAccess.CanAssign(roles)
            && found.Status is CaseStatus.InTriage or CaseStatus.Assigned or CaseStatus.InReview or CaseStatus.AwaitingResponse;
        CanWork = CaseAccess.CanWork(roles, userId, found) && found.Status != CaseStatus.Closed;
        CanReadNotes = CaseAccess.CanReadNotes(roles, userId, found);
        CanAddNote = CaseAccess.CanAddNote(roles, userId, found) && found.Status != CaseStatus.Closed;
        CanDecideClosure = CaseAccess.CanDecideClosure(roles) && found.Status == CaseStatus.PendingClosure;
        if (CanAssign)
        {
            Investigators = await staff.InvestigatorsAsync();
        }
    }
}
