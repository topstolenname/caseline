using Caseline.Web.Configuration;
using Microsoft.AspNetCore.Identity;

namespace Caseline.Web.Accounts;

/// <summary>Identity settings, shared by the web app and the setup command.</summary>
public static class IdentityConfiguration
{
    /// <summary>
    /// Minimum password length. COT-156, which governs password rules, has not
    /// been reviewed, so this is the project's own choice (D-018), not COT's.
    /// </summary>
    public const int PasswordMinimumLength = 12;

    public static void Configure(IdentityOptions options, SecuritySettings security)
    {
        // REQ-03 (AC-7): lock after N failed attempts (password or MFA code) for at least 120 minutes.
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = security.LockoutThreshold;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(security.LockoutMinutes);

        // REQ-01: user names are unique and simple.
        options.User.RequireUniqueEmail = false;
        options.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyz0123456789.-";

        options.Password.RequiredLength = PasswordMinimumLength;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;

        options.SignIn.RequireConfirmedAccount = false;
    }
}
