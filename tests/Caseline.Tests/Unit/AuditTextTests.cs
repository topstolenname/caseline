using Caseline.Domain.Auditing;

namespace Caseline.Tests.Unit;

[TestFixture]
[Category("REQ-37")]
public class AuditTextTests
{
    [Test]
    public void Text_longer_than_the_limit_is_cut_and_marked()
    {
        var result = AuditText.Bound(new string('x', 600), 500);

        Assert.That(result, Has.Length.EqualTo(500));
        Assert.That(result, Does.EndWith(AuditText.TruncationMarker));
    }

    [Test]
    public void Line_breaks_and_control_characters_are_replaced_so_one_record_cannot_look_like_two()
    {
        var result = AuditText.Bound("first line\r\nFAKE RECORD\tnext\0end", 500);

        Assert.That(result, Is.EqualTo("first line  FAKE RECORD next end"));
    }

    [Test]
    public void Short_text_is_kept_and_null_stays_null()
    {
        Assert.That(AuditText.Bound("CL-2026-0001", 64), Is.EqualTo("CL-2026-0001"));
        Assert.That(AuditText.Bound(null, 64), Is.Null);
    }

    [Test]
    public void Every_text_field_of_an_audit_record_is_bounded()
    {
        var huge = new string('y', 5_000);
        var context = new AuditContext(huge, huge, huge);

        var record = AuditRecord.Create("Test.Event", AuditOutcome.Success, context, DateTimeOffset.UtcNow,
            subjectType: huge, subjectId: huge, details: huge);

        Assert.Multiple(() =>
        {
            Assert.That(record.ActorId, Has.Length.EqualTo(AuditRecord.ActorIdMaxLength));
            Assert.That(record.Location, Has.Length.EqualTo(AuditRecord.LocationMaxLength));
            Assert.That(record.Source, Has.Length.EqualTo(AuditRecord.SourceMaxLength));
            Assert.That(record.SubjectType, Has.Length.EqualTo(AuditRecord.SubjectTypeMaxLength));
            Assert.That(record.SubjectId, Has.Length.EqualTo(AuditRecord.SubjectIdMaxLength));
            Assert.That(record.Details, Has.Length.EqualTo(AuditRecord.DetailsMaxLength));
        });
    }
}
