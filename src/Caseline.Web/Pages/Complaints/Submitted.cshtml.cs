using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Caseline.Web.Pages.Complaints;

/// <summary>Shows the reference number once, after a complaint is submitted.</summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SubmittedModel : PageModel
{
    public string? ReferenceNumber { get; private set; }

    public IActionResult OnGet()
    {
        ReferenceNumber = TempData["ComplaintReference"] as string;
        return ReferenceNumber is null ? RedirectToPage("File") : Page();
    }
}
