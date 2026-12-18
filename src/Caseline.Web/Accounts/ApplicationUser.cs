using Caseline.Domain.Accounts;
using Microsoft.AspNetCore.Identity;

namespace Caseline.Web.Accounts;

/// <summary>
/// A staff account. Built on ASP.NET Core Identity's user, which provides the
/// unique user name (REQ-01), password hash, lockout counters and MFA key.
/// </summary>
public class ApplicationUser : IdentityUser
{
    public const int DisplayNameMaxLength = 100;

    /// <summary>The one person this account belongs to (REQ-01).</summary>
    public string DisplayName { get; set; } = "";

    public UserType UserType { get; set; }

    /// <summary>True once the user has confirmed an authenticator app (REQ-02).</summary>
    public bool MfaEnrolled { get; set; }

    /// <summary>Disabled accounts cannot sign in. Accounts are disabled, never deleted.</summary>
    public bool IsDisabled { get; set; }

    /// <summary>When the current session started.</summary>
    public DateTimeOffset? LastSignInAtUtc { get; set; }

    /// <summary>When the session before that started, shown to the user after sign-in (REQ-07).</summary>
    public DateTimeOffset? PreviousSignInAtUtc { get; set; }
}
