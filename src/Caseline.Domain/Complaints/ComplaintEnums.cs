namespace Caseline.Domain.Complaints;

/// <summary>Who or what the complaint is about. Generic categories for a fictional bureau.</summary>
public enum ComplaintSubjectType
{
    InsuranceCompany = 1,
    Agent = 2,
    Adjuster = 3,
    Other = 4,
}

public enum ComplaintStatus
{
    /// <summary>Submitted by the public, waiting for intake review.</summary>
    Received = 1,

    /// <summary>Intake has opened a case for it.</summary>
    CaseOpened = 2,
}
