using Caseline.Domain.Auditing;
using Caseline.Domain.Cases;
using Caseline.Domain.Complaints;

namespace Caseline.Domain.Classification;

/// <summary>
/// The classification of each kind of data Caseline stores (REQ-25, RA-2,
/// KITS 4080). Screens show these labels next to the data they describe.
/// </summary>
public static class Classifications
{
    /// <summary>The complainant's name and contact details.</summary>
    public const DataClassification ComplainantDetails = DataClassification.Confidential;

    /// <summary>What the complainant wrote.</summary>
    public const DataClassification ComplaintNarrative = DataClassification.Confidential;

    /// <summary>The insurer or licensee complained about, and the complaint's reference number.</summary>
    public const DataClassification ComplaintSummary = DataClassification.Internal;

    /// <summary>A case's reference, category, unit, status and assignment.</summary>
    public const DataClassification CaseDetails = DataClassification.Internal;

    /// <summary>The case history (who did what, when).</summary>
    public const DataClassification CaseHistory = DataClassification.Internal;

    /// <summary>Investigators' and supervisors' working notes.</summary>
    public const DataClassification CaseNotes = DataClassification.Confidential;

    /// <summary>How many cases are in each status.</summary>
    public const DataClassification CaseStatusCounts = DataClassification.Open;

    /// <summary>Audit records (who did what, when, from where).</summary>
    public const DataClassification AuditRecords = DataClassification.Confidential;

    /// <summary>Staff accounts: user names, display names, roles and account status.</summary>
    public const DataClassification StaffAccounts = DataClassification.Internal;

    /// <summary>
    /// The label for a whole domain entity: the level of its most sensitive part
    /// (KITS 4080). Staff accounts live in the web project, so their label is
    /// <see cref="StaffAccounts"/>.
    /// </summary>
    public static DataClassification Of(Type entityType) =>
        entityType == typeof(Complaint) ? ComplainantDetails
        : entityType == typeof(Case) ? ComplainantDetails // a case includes its complaint
        : entityType == typeof(CaseNote) ? CaseNotes
        : entityType == typeof(CaseEvent) ? CaseHistory
        : entityType == typeof(AuditRecord) ? AuditRecords
        : throw new ArgumentException($"No classification defined for {entityType.Name}.");
}
