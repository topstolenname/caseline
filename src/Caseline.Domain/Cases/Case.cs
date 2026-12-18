namespace Caseline.Domain.Cases;

/// <summary>
/// A case. This is the minimal version introduced in M1 so the audit rules have
/// something real to protect; routing, assignment and closure arrive in M3.
/// </summary>
public sealed class Case
{
    public const int ReferenceNumberMaxLength = 20;

    private Case()
    {
    }

    public int Id { get; private set; }

    public string ReferenceNumber { get; private set; } = "";

    public CaseStatus Status { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static Case Open(string referenceNumber, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(referenceNumber) || referenceNumber.Length > ReferenceNumberMaxLength
            || !referenceNumber.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'))
        {
            throw new ArgumentException("Reference number must be 1-20 letters, digits or hyphens.", nameof(referenceNumber));
        }

        return new Case
        {
            ReferenceNumber = referenceNumber,
            Status = CaseStatus.New,
            CreatedAtUtc = now.ToUniversalTime(),
        };
    }
}
