using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Caseline.Web.Pages;

/// <summary>
/// The accessibility statement, linked from every page's footer. KITS 7025 asks
/// that every Commonwealth web page link to the accessibility policy (REQ-27).
/// </summary>
public class AccessibilityModel : PageModel
{
    public void OnGet()
    {
    }
}
