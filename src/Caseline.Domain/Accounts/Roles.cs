namespace Caseline.Domain.Accounts;

/// <summary>The five staff roles. Each account has exactly one.</summary>
public static class Roles
{
    public const string IntakeSpecialist = "IntakeSpecialist";
    public const string Investigator = "Investigator";
    public const string Supervisor = "Supervisor";
    public const string Administrator = "Administrator";
    public const string Auditor = "Auditor";

    public static readonly IReadOnlyList<string> All =
        [IntakeSpecialist, Investigator, Supervisor, Administrator, Auditor];

    /// <summary>Roles that count as privileged accounts for ENT-201 (AC-7, IA-2(1)).</summary>
    public static readonly IReadOnlyList<string> Privileged = [Administrator];

    public static string DisplayName(string role) => role switch
    {
        IntakeSpecialist => "Intake Specialist",
        _ => role,
    };
}
