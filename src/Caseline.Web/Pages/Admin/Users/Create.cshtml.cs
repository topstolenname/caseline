using System.ComponentModel.DataAnnotations;
using Caseline.Domain.Accounts;
using Caseline.Domain.Auditing;
using Caseline.Web.Accounts;
using Caseline.Web.Auditing;
using Caseline.Web.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Caseline.Web.Pages.Admin.Users;

/// <summary>
/// Creates a staff account with one role and a generated temporary password.
/// Creating an account is a privileged function and is audited (REQ-12, REQ-19).
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class CreateModel(
    AccountService accounts, UserManager<ApplicationUser> userManager, AuditLog audit, CaselineDbContext db) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? CreatedUserName { get; private set; }

    public string? TemporaryPassword { get; private set; }

    public IEnumerable<SelectListItem> RoleOptions =>
        Roles.All.Select(r => new SelectListItem(Roles.DisplayName(r), r));

    public class InputModel
    {
        [Required(ErrorMessage = "Enter a user name.")]
        [RegularExpression(ApplicationUser.UserNamePattern,
            ErrorMessage = "Use 3 to 32 lowercase letters, digits, dots or hyphens, starting with a letter or digit.")]
        public string UserName { get; set; } = "";

        [Required(ErrorMessage = "Enter the person's full name.")]
        [StringLength(ApplicationUser.DisplayNameMaxLength, ErrorMessage = "Names are at most 100 characters.")]
        [RegularExpression(@"^[\p{L}][\p{L} .'\-]*\z", ErrorMessage = "Use letters, spaces, dots, apostrophes and hyphens only.")]
        public string DisplayName { get; set; } = "";

        [Required(ErrorMessage = "Choose a user type.")]
        public UserType? UserType { get; set; }

        [Required(ErrorMessage = "Choose a role.")]
        public string Role { get; set; } = "";
    }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        // Allowed values are checked on the server, not just offered in the form (REQ-20).
        // The model binder's own message for an unknown value ("The value '99' is invalid.")
        // does not say how to fix it, so it is replaced (REQ-21).
        if (ModelState["Input.UserType"]?.Errors.Count > 0 || (Input.UserType is { } type && !Enum.IsDefined(type)))
        {
            ModelState.Remove("Input.UserType");
            ModelState.AddModelError("Input.UserType", "Choose a user type from the list.");
        }

        if (!string.IsNullOrEmpty(Input.Role) && !Roles.All.Contains(Input.Role))
        {
            ModelState.AddModelError("Input.Role", "Choose a role from the list.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var password = AccountService.GenerateTemporaryPassword();

        // The account and the administrator's "account created" record are saved together, or not at all.
        await using var transaction = await db.Database.BeginTransactionAsync();
        var result = await accounts.CreateAsync(Input.UserName, Input.DisplayName.Trim(), Input.UserType!.Value, Input.Role, password);
        if (!result.Succeeded)
        {
            await transaction.RollbackAsync();
            db.ChangeTracker.Clear();
            var duplicate = result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.DuplicateUserName));
            await audit.WriteAsync("Admin.AccountCreated", AuditOutcome.Failure, "UserName", Input.UserName,
                duplicate ? "User name already exists." : "Account could not be created.");
            ModelState.AddModelError(string.Empty,
                duplicate ? "That user name is already taken. Choose another." : "The account could not be created. Try again.");
            return Page();
        }

        var user = await userManager.FindByNameAsync(Input.UserName);
        await audit.WriteAsync("Admin.AccountCreated", AuditOutcome.Success, "User", user!.Id, $"Role={Input.Role}");
        await transaction.CommitAsync();

        CreatedUserName = Input.UserName;
        TemporaryPassword = password;
        return Page();
    }
}
