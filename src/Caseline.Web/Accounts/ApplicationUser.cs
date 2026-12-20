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

    /// <summary>
    /// The user name format: 3 to 32 lowercase letters, digits, dots or hyphens.
    /// Because it allows no uppercase letters and every valid password must have
    /// one (D-018), no valid password can match it. The sign-in page relies on
    /// that when deciding whether a typed user name is safe to audit (D-017).
    /// </summary>
    public const string UserNamePattern = @"^[a-z0-9][a-z0-9.\-]{2,31}\z";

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

    /// <summary>When the account was created. Counts as activity for an account that has never signed in (REQ-13).</summary>
    public DateTimeOffset CreatedAtUtc { get; set; }

    /// <summary>When an administrator last re-enabled the account. Restarts the inactivity count (REQ-13).</summary>
    public DateTimeOffset? EnabledAtUtc { get; set; }

    /// <summary>When the account was last active, for the 90-day rule (REQ-13).</summary>
    public DateTimeOffset LastActiveAt() => AccountInactivity.LastActiveAt(CreatedAtUtc, LastSignInAtUtc, EnabledAtUtc);

    /// <summary>True if the account has not been active for <paramref name="days"/> days (REQ-13).</summary>
    public bool IsInactive(DateTimeOffset now, int days) => AccountInactivity.IsInactive(LastActiveAt(), now, days);
}
