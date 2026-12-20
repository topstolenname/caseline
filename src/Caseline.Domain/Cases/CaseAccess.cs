using Caseline.Domain.Accounts;

namespace Caseline.Domain.Cases;

/// <summary>
/// Which roles may see and do what with cases (REQ-09, the role table in
/// requirements). Pages call these checks on the server before every action;
/// hiding a button is never the control.
///
///   Intake Specialist: see the complaint queue and all cases (not notes); open and route cases.
///   Investigator:      see and work only cases assigned to them; propose closure.
///   Supervisor:        see all cases; assign; approve or return a proposed closure; add notes.
///   Administrator:     no access to complaints or cases (REQ-11).
///   Auditor:           no access to complaints or cases (the audit log only).
/// </summary>
public static class CaseAccess
{
    /// <summary>
    /// Intake, investigators and supervisors. Only they see anything about cases,
    /// including the status counts on staff home (REQ-11).
    /// </summary>
    public static bool HandlesCases(IReadOnlyCollection<string> roles) =>
        roles.Contains(Roles.IntakeSpecialist) || roles.Contains(Roles.Investigator) || roles.Contains(Roles.Supervisor);

    public static bool CanReviewComplaints(IReadOnlyCollection<string> roles) =>
        roles.Contains(Roles.IntakeSpecialist);

    public static bool CanOpenAndRoute(IReadOnlyCollection<string> roles) =>
        roles.Contains(Roles.IntakeSpecialist);

    public static bool CanView(IReadOnlyCollection<string> roles, string userId, Case @case) =>
        roles.Contains(Roles.Supervisor)
        || roles.Contains(Roles.IntakeSpecialist)
        || (roles.Contains(Roles.Investigator) && @case.AssignedInvestigatorId == userId);

    public static bool CanAssign(IReadOnlyCollection<string> roles) =>
        roles.Contains(Roles.Supervisor);

    public static bool CanWork(IReadOnlyCollection<string> roles, string userId, Case @case) =>
        roles.Contains(Roles.Investigator) && @case.AssignedInvestigatorId == userId;

    public static bool CanAddNote(IReadOnlyCollection<string> roles, string userId, Case @case) =>
        CanWork(roles, userId, @case) || roles.Contains(Roles.Supervisor);

    /// <summary>Notes are Confidential working papers: intake does not need them, so does not see them.</summary>
    public static bool CanReadNotes(IReadOnlyCollection<string> roles, string userId, Case @case) =>
        CanAddNote(roles, userId, @case);

    public static bool CanDecideClosure(IReadOnlyCollection<string> roles) =>
        roles.Contains(Roles.Supervisor);
}
