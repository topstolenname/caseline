namespace Caseline.Domain.Classification;

/// <summary>
/// The three data classification levels in KITS 4080 (REQ-25). When data
/// depends on more sensitive data, the more sensitive level applies.
/// </summary>
public enum DataClassification
{
    /// <summary>Can be published, such as counts of cases by status.</summary>
    Open = 1,

    /// <summary>For bureau staff only, such as a case's status, unit and assignment.</summary>
    Internal = 2,

    /// <summary>Restricted to staff working the case, such as complainant details, the complaint narrative and notes.</summary>
    Confidential = 3,
}
