using System.Globalization;
using Caseline.Domain.Accounts;

namespace Caseline.Web.Configuration;

/// <summary>
/// Security settings (REQ-36). They are read only from deployment configuration
/// (appsettings.json, overridable by environment variables), never from the
/// database or a screen in the app, so a compromised account cannot weaken them.
/// If any value is missing or out of range, <see cref="Load"/> throws and the
/// app does not start.
/// </summary>
public sealed class SecuritySettings
{
    public const string SectionName = "Security";

    /// <summary>
    /// The shortest audit retention period this project accepts (REQ-38).
    /// ENT-201 AU-11 leaves the period to the agency; 365 days is this
    /// project's own choice, not a Commonwealth requirement. See D-014.
    /// </summary>
    public const int MinimumAuditRetentionDays = 365;

    /// <summary>Failed sign-ins before lockout. ENT-201 AC-7: at most 3.</summary>
    public required int LockoutThreshold { get; init; }

    /// <summary>How long a locked account stays locked. ENT-201 AC-7: at least 120 minutes.</summary>
    public required int LockoutMinutes { get; init; }

    /// <summary>Whether staff must complete MFA. Must be true (REQ-02).</summary>
    public required bool RequireMfa { get; init; }

    /// <summary>Minutes of inactivity before a session ends. REQ-06: at most 15.</summary>
    public required int IdleTimeoutMinutes { get; init; }

    /// <summary>Days an audit record must be kept before it may be pruned (REQ-38).</summary>
    public required int AuditRetentionDays { get; init; }

    /// <summary>Days without use before an account is disabled. REQ-13, ENT-201 AC-2(3): at most 90.</summary>
    public required int InactiveAccountDays { get; init; }

    public static SecuritySettings Load(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        var errors = new List<string>();

        var settings = new SecuritySettings
        {
            LockoutThreshold = ReadInt(section, nameof(LockoutThreshold), min: 1, max: 3, errors),
            LockoutMinutes = ReadInt(section, nameof(LockoutMinutes), min: 120, max: 10_080, errors),
            RequireMfa = ReadRequiredTrue(section, nameof(RequireMfa), errors),
            IdleTimeoutMinutes = ReadInt(section, nameof(IdleTimeoutMinutes), min: 1, max: 15, errors),
            AuditRetentionDays = ReadInt(section, nameof(AuditRetentionDays), min: MinimumAuditRetentionDays, max: 36_500, errors),
            InactiveAccountDays = ReadInt(section, nameof(InactiveAccountDays), min: 1, max: AccountInactivity.MaximumDays, errors),
        };

        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                "Security configuration is missing or invalid, so the app will not start:\n  - "
                + string.Join("\n  - ", errors));
        }

        return settings;
    }

    private static int ReadInt(IConfigurationSection section, string key, int min, int max, List<string> errors)
    {
        var raw = section[key];
        if (string.IsNullOrWhiteSpace(raw))
        {
            errors.Add($"{SectionName}:{key} is missing.");
            return 0;
        }

        if (!int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            || value < min || value > max)
        {
            errors.Add($"{SectionName}:{key} must be a whole number from {min} to {max}.");
            return 0;
        }

        return value;
    }

    private static bool ReadRequiredTrue(IConfigurationSection section, string key, List<string> errors)
    {
        var raw = section[key];
        if (string.IsNullOrWhiteSpace(raw))
        {
            errors.Add($"{SectionName}:{key} is missing.");
            return false;
        }

        if (!bool.TryParse(raw, out var value) || !value)
        {
            errors.Add($"{SectionName}:{key} must be true.");
            return false;
        }

        return true;
    }
}
