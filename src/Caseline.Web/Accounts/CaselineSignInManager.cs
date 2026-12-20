using Caseline.Web.Configuration;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Caseline.Web.Accounts;

/// <summary>
/// Identity's sign-in manager with one addition: a disabled account is not
/// allowed to sign in, whatever its password, and neither is an account that
/// has not been used for <see cref="SecuritySettings.InactiveAccountDays"/>
/// days (REQ-13), even if the daily job has not disabled it yet. Identity asks
/// this before checking the password and again at the MFA step, so it covers
/// both. It only refuses: the sign-in page records the account as disabled.
/// </summary>
public class CaselineSignInManager(
    UserManager<ApplicationUser> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory,
    IOptions<IdentityOptions> optionsAccessor,
    ILogger<SignInManager<ApplicationUser>> logger,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<ApplicationUser> confirmation,
    SecuritySettings security,
    TimeProvider clock)
    : SignInManager<ApplicationUser>(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
{
    public override async Task<bool> CanSignInAsync(ApplicationUser user) =>
        !user.IsDisabled
        && !user.IsInactive(clock.GetUtcNow(), security.InactiveAccountDays)
        && await base.CanSignInAsync(user);
}
