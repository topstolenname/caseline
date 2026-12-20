using System.ComponentModel.DataAnnotations;
using Caseline.Domain.Auditing;
using Caseline.Domain.Cases;
using Caseline.Domain.Complaints;
using Caseline.Web.Auditing;
using Caseline.Web.Data;
using Caseline.Web.Validation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Caseline.Web.Pages.Complaints;

/// <summary>
/// The public complaint form (no sign-in). A complaint and its audit record are
/// saved together; the audit record never contains what the complainant wrote (REQ-37).
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class FileModel(CaselineDbContext db, AuditLog audit, TimeProvider clock) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [Required(ErrorMessage = "Enter your name.")]
        [StringLength(Complaint.NameMaxLength, ErrorMessage = "Your name can be at most 100 characters.")]
        [PlainText]
        public string ComplainantName { get; set; } = "";

        [StringLength(Complaint.EmailMaxLength, ErrorMessage = "Email addresses can be at most 254 characters.")]
        [EmailAddress(ErrorMessage = "Enter an email address like name@example.com.")]
        [PlainText]
        public string? ContactEmail { get; set; }

        [RegularExpression(@"^[0-9 ()+.\-]{7,20}\z", ErrorMessage = "Enter a phone number using digits, spaces, brackets, dots, hyphens or +.")]
        public string? ContactPhone { get; set; }

        [Required(ErrorMessage = "Choose who the complaint is about.")]
        public ComplaintSubjectType? SubjectType { get; set; }

        [Required(ErrorMessage = "Enter the name of the company or person.")]
        [StringLength(Complaint.SubjectNameMaxLength, ErrorMessage = "The name can be at most 150 characters.")]
        [PlainText]
        public string SubjectName { get; set; } = "";

        [Required(ErrorMessage = "Describe what happened.")]
        [StringLength(Complaint.NarrativeMaxLength, MinimumLength = Complaint.NarrativeMinLength,
            ErrorMessage = "Describe what happened in 20 to 4,000 characters.")]
        [PlainText(AllowLineBreaks = true)]
        public string Narrative { get; set; } = "";
    }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        // REQ-20: allowed values are checked on the server, not just offered in the form.
        if (ModelState["Input.SubjectType"]?.Errors.Count > 0 || (Input.SubjectType is { } type && !Enum.IsDefined(type)))
        {
            ModelState.Remove("Input.SubjectType");
            ModelState.AddModelError("Input.SubjectType", "Choose who the complaint is about from the list.");
        }

        if (string.IsNullOrWhiteSpace(Input.ContactEmail) && string.IsNullOrWhiteSpace(Input.ContactPhone))
        {
            ModelState.AddModelError("Input.ContactEmail", "Enter an email address or a phone number so we can contact you.");
        }

        if (!string.IsNullOrWhiteSpace(Input.Narrative) && Input.Narrative.Trim().Length < Complaint.NarrativeMinLength)
        {
            ModelState.AddModelError("Input.Narrative", "Describe what happened in 20 to 4,000 characters.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        // The rate limit counts submissions per client address (D-026). A request with
        // no address would share one count with every other such request, so it is
        // refused instead. Kestrel always knows the address of a TCP client.
        if (HttpContext.Connection.RemoteIpAddress is null)
        {
            return BadRequest();
        }

        var complaint = Complaint.Submit(
            ReferenceNumbers.NewComplaintReference(), Input.ComplainantName, Input.ContactEmail, Input.ContactPhone,
            Input.SubjectType!.Value, Input.SubjectName, Input.Narrative, clock.GetUtcNow());
        db.Complaints.Add(complaint);
        db.AuditRecords.Add(audit.Create("Complaint.Submitted", AuditOutcome.Success, "Complaint", complaint.ReferenceNumber,
            $"Subject type {complaint.SubjectType}."));
        await db.SaveChangesAsync();

        TempData["ComplaintReference"] = complaint.ReferenceNumber;
        return RedirectToPage("Submitted");
    }
}
