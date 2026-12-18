using Caseline.Domain.Auditing;

namespace Caseline.Tests.Unit;

[TestFixture]
public class AuditRecordTests
{
    private static readonly AuditContext Context = new("user-42", "/Cases/Assign", "203.0.113.7");

    [Test]
    [Category("REQ-15")]
    public void A_record_answers_what_when_where_source_outcome_and_who()
    {
        var when = new DateTimeOffset(2026, 12, 17, 15, 30, 0, TimeSpan.Zero);

        var record = AuditRecord.Create("Case.Assigned", AuditOutcome.Success, Context, when,
            subjectType: "Case", subjectId: "CL-2026-0001");

        Assert.Multiple(() =>
        {
            Assert.That(record.EventType, Is.EqualTo("Case.Assigned"), "what");
            Assert.That(record.OccurredAtUtc, Is.EqualTo(when), "when");
            Assert.That(record.Location, Is.EqualTo("/Cases/Assign"), "where");
            Assert.That(record.Source, Is.EqualTo("203.0.113.7"), "source");
            Assert.That(record.Outcome, Is.EqualTo(AuditOutcome.Success), "outcome");
            Assert.That(record.ActorId, Is.EqualTo("user-42"), "who");
            Assert.That(record.SubjectType, Is.EqualTo("Case"), "what object");
            Assert.That(record.SubjectId, Is.EqualTo("CL-2026-0001"), "which object");
        });
    }

    [TestCase(" ")]
    [TestCase("\0")]
    [TestCase("\t\r\n")]
    [Category("REQ-15")]
    public void A_record_without_an_actor_is_refused(string actorId)
    {
        var noActor = new AuditContext(actorId, "/x", "127.0.0.1");

        Assert.Throws<ArgumentException>(() =>
            AuditRecord.Create("Case.Assigned", AuditOutcome.Success, noActor, DateTimeOffset.UtcNow));
    }

    [TestCase("")]
    [TestCase("Case Assigned")]
    [TestCase("Case.Assigned;DROP")]
    [Category("REQ-15")]
    public void Event_types_must_be_plain_identifiers(string eventType)
    {
        Assert.Throws<ArgumentException>(() =>
            AuditRecord.Create(eventType, AuditOutcome.Success, Context, DateTimeOffset.UtcNow));
    }

    [Test]
    [Category("REQ-16")]
    public void A_local_time_is_converted_to_UTC()
    {
        var eastern = new DateTimeOffset(2026, 12, 17, 10, 30, 0, TimeSpan.FromHours(-5));

        var record = AuditRecord.Create("Case.Assigned", AuditOutcome.Success, Context, eastern);

        Assert.That(record.OccurredAtUtc.Offset, Is.EqualTo(TimeSpan.Zero));
        Assert.That(record.OccurredAtUtc, Is.EqualTo(new DateTimeOffset(2026, 12, 17, 15, 30, 0, TimeSpan.Zero)));
    }
}
