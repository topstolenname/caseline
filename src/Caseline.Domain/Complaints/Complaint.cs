namespace Caseline.Domain.Complaints;

/// <summary>
/// A complaint filed by a member of the public through the public form.
/// The complainant's details and narrative are Confidential (REQ-25).
/// </summary>
public sealed class Complaint
{
    public const int ReferenceNumberLength = 11; // "CJ-" + 8 characters
    public const int NameMaxLength = 100;
    public const int EmailMaxLength = 254;
    public const int PhoneMaxLength = 20;
    public const int SubjectNameMaxLength = 150;
    public const int NarrativeMinLength = 20;
    public const int NarrativeMaxLength = 4000;

    private Complaint()
    {
    }

    public int Id { get; private set; }

    /// <summary>The number given to the complainant. Random, so numbers cannot be guessed in sequence.</summary>
    public string ReferenceNumber { get; private set; } = "";

    public DateTimeOffset SubmittedAtUtc { get; private set; }

    public string ComplainantName { get; private set; } = "";

    public string? ContactEmail { get; private set; }

    public string? ContactPhone { get; private set; }

    public ComplaintSubjectType SubjectType { get; private set; }

    /// <summary>The name of the insurer or licensee the complaint is about.</summary>
    public string SubjectName { get; private set; } = "";

    public string Narrative { get; private set; } = "";

    public ComplaintStatus Status { get; private set; }

    /// <summary>
    /// Records a new complaint. The web form validates input first (REQ-20);
    /// these checks repeat the essentials so no other caller can skip them.
    /// </summary>
    public static Complaint Submit(
        string referenceNumber, string complainantName, string? contactEmail, string? contactPhone,
        ComplaintSubjectType subjectType, string subjectName, string narrative, DateTimeOffset now)
    {
        Require(referenceNumber.Length == ReferenceNumberLength, "Reference number has the wrong length.");
        Require(!string.IsNullOrWhiteSpace(complainantName) && complainantName.Trim().Length <= NameMaxLength, "Name is required.");
        Require(!string.IsNullOrWhiteSpace(contactEmail) || !string.IsNullOrWhiteSpace(contactPhone), "An email address or phone number is required.");
        Require(contactEmail is null || contactEmail.Trim().Length <= EmailMaxLength, "Email address is too long.");
        Require(contactPhone is null || contactPhone.Trim().Length <= PhoneMaxLength, "Phone number is too long.");
        Require(Enum.IsDefined(subjectType), "Unknown subject type.");
        Require(!string.IsNullOrWhiteSpace(subjectName) && subjectName.Trim().Length <= SubjectNameMaxLength, "Subject name is required.");
        Require(narrative.Trim().Length is >= NarrativeMinLength and <= NarrativeMaxLength, "Narrative length is out of range.");

        return new Complaint
        {
            ReferenceNumber = referenceNumber,
            ComplainantName = complainantName.Trim(),
            ContactEmail = string.IsNullOrWhiteSpace(contactEmail) ? null : contactEmail.Trim(),
            ContactPhone = string.IsNullOrWhiteSpace(contactPhone) ? null : contactPhone.Trim(),
            SubjectType = subjectType,
            SubjectName = subjectName.Trim(),
            Narrative = narrative.Trim(),
            Status = ComplaintStatus.Received,
            SubmittedAtUtc = now.ToUniversalTime(),
        };
    }

    /// <summary>Called by <see cref="Cases.Case.Open"/> when intake opens a case for this complaint.</summary>
    internal void MarkCaseOpened()
    {
        if (Status != ComplaintStatus.Received)
        {
            throw new Cases.CaseRuleException("A case has already been opened for this complaint.");
        }

        Status = ComplaintStatus.CaseOpened;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new ArgumentException(message);
        }
    }
}
