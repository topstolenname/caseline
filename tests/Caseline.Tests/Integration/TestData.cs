using Caseline.Domain.Auditing;
using Caseline.Domain.Complaints;

namespace Caseline.Tests.Integration;

/// <summary>Synthetic values for integration tests (REQ-34).</summary>
internal static class TestData
{
    public static readonly AuditContext Context = new("test-user", "/tests", "192.0.2.1");

    /// <summary>An obviously fictional complaint.</summary>
    public static Complaint Complaint(string reference) => Caseline.Domain.Complaints.Complaint.Submit(
        reference, "Pat Example", "pat@example.test", null, ComplaintSubjectType.InsuranceCompany,
        "Example Mutual (fictional)", "A synthetic complaint narrative used only in tests.", DateTimeOffset.UtcNow);
}
