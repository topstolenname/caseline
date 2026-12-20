using Caseline.Domain.Cases;
using Caseline.Domain.Classification;
using Caseline.Domain.Complaints;

namespace Caseline.Tests.Unit;

/// <summary>The case lifecycle and its rules, without a database or web server.</summary>
[TestFixture]
public class CaseTests
{
    private const string Intake = "intake-1";
    private const string Supervisor = "supervisor-1";
    private const string OtherSupervisor = "supervisor-2";
    private const string Investigator = "investigator-1";
    private const string OtherInvestigator = "investigator-2";
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 15, 0, 0, TimeSpan.Zero);

    private static Complaint NewComplaint() => Complaint.Submit(
        ReferenceNumbers.NewComplaintReference(), "Pat Example", "pat@example.test", null,
        ComplaintSubjectType.Agent, "Example Agency (fictional)", "A synthetic complaint narrative.", Now);

    private static Case NewCase() =>
        Case.Open(NewComplaint(), ReferenceNumbers.NewCaseReference(Now), CaseCategory.ClaimHandling, Intake, Now);

    /// <summary>A case that has reached Pending Closure, proposed by <see cref="Investigator"/>.</summary>
    private static Case PendingClosure()
    {
        var c = NewCase();
        c.Route(CaseUnit.ConsumerServices, Intake, Now);
        c.Assign(Investigator, "Ivy Investigator", Supervisor, Now);
        c.StartReview(Investigator, Now);
        c.ProposeClosure(CaseDisposition.NoViolationFound, Investigator, Now);
        return c;
    }

    [Test]
    [Category("REQ-26")]
    public void A_case_goes_from_opening_to_closing_and_every_step_is_in_its_history()
    {
        var c = NewCase();
        c.Route(CaseUnit.MarketConduct, Intake, Now);
        c.Assign(Investigator, "Ivy Investigator", Supervisor, Now);
        c.StartReview(Investigator, Now);
        c.RequestResponse(Investigator, Now);
        c.RecordResponse(Investigator, Now);
        c.AddNote("Synthetic working note.", Investigator, actorIsSupervisor: false, Now);
        c.ProposeClosure(CaseDisposition.ResolvedWithComplainant, Investigator, Now);
        c.ApproveClosure(OtherSupervisor, Now);

        Assert.Multiple(() =>
        {
            Assert.That(c.Status, Is.EqualTo(CaseStatus.Closed));
            Assert.That(c.Complaint.Status, Is.EqualTo(ComplaintStatus.CaseOpened));
            Assert.That(c.ClosedById, Is.EqualTo(OtherSupervisor));
            Assert.That(c.Events.Select(e => e.Kind), Is.EqualTo(new[]
            {
                CaseEventKind.Opened, CaseEventKind.Routed, CaseEventKind.Assigned, CaseEventKind.ReviewStarted,
                CaseEventKind.ResponseRequested, CaseEventKind.ResponseRecorded, CaseEventKind.NoteAdded,
                CaseEventKind.ClosureProposed, CaseEventKind.Closed,
            }));
            Assert.That(c.Events.Select(e => e.ActorId), Is.EqualTo(new[]
            {
                Intake, Intake, Supervisor, Investigator, Investigator, Investigator, Investigator, Investigator, OtherSupervisor,
            }));
        });
    }

    [Test]
    [Category("REQ-26")]
    public void A_status_change_that_skips_a_step_is_refused()
    {
        var c = NewCase();

        Assert.Throws<CaseRuleException>(() => c.Assign(Investigator, "Ivy", Supervisor, Now), "assign before routing");
        Assert.Throws<CaseRuleException>(() => c.ProposeClosure(CaseDisposition.NoViolationFound, Investigator, Now), "propose before review");
        Assert.Throws<CaseRuleException>(() => c.ApproveClosure(Supervisor, Now), "approve before proposal");
        Assert.That(c.Status, Is.EqualTo(CaseStatus.New));
        Assert.That(c.Events, Has.Count.EqualTo(1));
    }

    [Test]
    [Category("REQ-26")]
    public void A_complaint_can_have_only_one_case()
    {
        var complaint = NewComplaint();
        Case.Open(complaint, ReferenceNumbers.NewCaseReference(Now), CaseCategory.Other, Intake, Now);

        Assert.Throws<CaseRuleException>(() =>
            Case.Open(complaint, ReferenceNumbers.NewCaseReference(Now), CaseCategory.Other, Intake, Now));
    }

    [Test]
    [Category("REQ-09")]
    public void Only_the_assigned_investigator_can_work_the_case()
    {
        var c = NewCase();
        c.Route(CaseUnit.ConsumerServices, Intake, Now);
        c.Assign(Investigator, "Ivy", Supervisor, Now);

        Assert.Throws<CaseRuleException>(() => c.StartReview(OtherInvestigator, Now));
        Assert.Throws<CaseRuleException>(() => c.AddNote("Not my case.", OtherInvestigator, actorIsSupervisor: false, Now));
    }

    [Test]
    [Category("REQ-10")]
    public void The_investigator_who_proposed_closure_cannot_approve_it_even_with_the_supervisor_role()
    {
        var c = PendingClosure();

        var ex = Assert.Throws<CaseRuleException>(() => c.ApproveClosure(Investigator, Now));
        Assert.That(ex!.Message, Does.Contain("another supervisor"));
        Assert.That(c.Status, Is.EqualTo(CaseStatus.PendingClosure));
    }

    [Test]
    [Category("REQ-10")]
    public void Someone_who_was_assigned_the_case_earlier_cannot_approve_its_closure()
    {
        var c = NewCase();
        c.Route(CaseUnit.ConsumerServices, Intake, Now);
        c.Assign(OtherInvestigator, "Earlier Investigator", Supervisor, Now);
        c.Assign(Investigator, "Ivy Investigator", Supervisor, Now);
        c.StartReview(Investigator, Now);
        c.ProposeClosure(CaseDisposition.NoViolationFound, Investigator, Now);

        Assert.That(c.Investigated(OtherInvestigator), Is.True);
        Assert.Throws<CaseRuleException>(() => c.ApproveClosure(OtherInvestigator, Now));
    }

    [Test]
    [Category("REQ-10")]
    public void A_supervisor_who_did_not_investigate_can_approve_closure()
    {
        var c = PendingClosure();

        c.ApproveClosure(Supervisor, Now);

        Assert.That(c.Status, Is.EqualTo(CaseStatus.Closed));
    }

    [Test]
    [Category("REQ-26")]
    public void A_returned_closure_goes_back_to_review_and_clears_the_proposal()
    {
        var c = PendingClosure();

        c.ReturnForMoreWork(Supervisor, Now);

        Assert.That(c.Status, Is.EqualTo(CaseStatus.InReview));
        Assert.That(c.ProposedDisposition, Is.Null);
        Assert.That(c.Investigated(Investigator), Is.True, "the proposer still counts as having investigated");
    }

    [Test]
    [Category("REQ-10")]
    public void A_supervisor_who_added_a_note_cannot_approve_the_closure_but_another_supervisor_can()
    {
        var c = NewCase();
        c.Route(CaseUnit.ConsumerServices, Intake, Now);
        c.Assign(Investigator, "Ivy Investigator", Supervisor, Now);
        c.StartReview(Investigator, Now);
        c.AddNote("Synthetic note: the decisive finding.", OtherSupervisor, actorIsSupervisor: true, Now);
        c.ProposeClosure(CaseDisposition.NoViolationFound, Investigator, Now);

        Assert.Throws<CaseRuleException>(() => c.ApproveClosure(OtherSupervisor, Now));
        Assert.That(c.Status, Is.EqualTo(CaseStatus.PendingClosure));

        c.ApproveClosure(Supervisor, Now);
        Assert.That(c.Status, Is.EqualTo(CaseStatus.Closed), "assigning the case is not investigating it");
    }

    [Test]
    [Category("REQ-37")]
    public void History_records_that_a_note_was_added_but_not_what_it_says()
    {
        var c = NewCase();
        c.Route(CaseUnit.ConsumerServices, Intake, Now);
        c.Assign(Investigator, "Ivy", Supervisor, Now);

        c.AddNote("Secret working detail 4471.", Investigator, actorIsSupervisor: false, Now);

        Assert.That(c.Events.Any(e => e.Summary.Contains("4471")), Is.False);
        Assert.That(c.Notes.Single().Text, Is.EqualTo("Secret working detail 4471."));
    }

    [Test]
    [Category("REQ-20")]
    public void A_complaint_needs_a_way_to_contact_the_complainant()
    {
        Assert.Throws<ArgumentException>(() => Complaint.Submit(
            ReferenceNumbers.NewComplaintReference(), "Pat Example", null, " ",
            ComplaintSubjectType.Agent, "Example Agency", "A synthetic complaint narrative.", Now));
    }

    [Test]
    [Category("REQ-20")]
    public void A_narrative_padded_with_spaces_does_not_count_the_spaces()
    {
        Assert.Throws<ArgumentException>(() => Complaint.Submit(
            ReferenceNumbers.NewComplaintReference(), "Pat Example", "pat@example.test", null,
            ComplaintSubjectType.Agent, "Example Agency", "Too short." + new string(' ', 30), Now));
    }

    [Test]
    [Category("REQ-26")]
    public void Adding_a_note_counts_as_a_change_to_the_case()
    {
        var c = NewCase();
        c.Route(CaseUnit.ConsumerServices, Intake, Now);
        c.Assign(Investigator, "Ivy", Supervisor, Now);
        var before = c.Revision;

        c.AddNote("A synthetic note at the same moment.", Supervisor, actorIsSupervisor: true, Now);

        Assert.That(c.Revision, Is.EqualTo(before + 1));
        Assert.That(c.Revision, Is.EqualTo(c.Events.Count), "one revision per history entry");
    }

    [Test]
    [Category("REQ-20")]
    public void A_note_must_not_be_empty_or_too_long()
    {
        var c = NewCase();
        c.Route(CaseUnit.ConsumerServices, Intake, Now);
        c.Assign(Investigator, "Ivy", Supervisor, Now);

        Assert.Throws<CaseRuleException>(() => c.AddNote("   ", Investigator, false, Now));
        Assert.Throws<CaseRuleException>(() => c.AddNote(new string('x', CaseNote.TextMaxLength + 1), Investigator, false, Now));
    }

    [Test]
    public void Reference_numbers_have_the_documented_shape()
    {
        Assert.That(ReferenceNumbers.NewComplaintReference(), Does.Match("^CJ-[A-Z2-9]{8}$").And.Length.EqualTo(Complaint.ReferenceNumberLength));
        Assert.That(ReferenceNumbers.NewCaseReference(Now), Does.Match("^K-2026-[A-Z2-9]{6}$").And.Length.EqualTo(Case.ReferenceNumberLength));
    }

    [Test]
    [Category("REQ-25")]
    public void Every_entity_has_a_classification_and_contact_details_and_notes_are_confidential()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Classifications.Of(typeof(Complaint)), Is.EqualTo(DataClassification.Confidential));
            Assert.That(Classifications.Of(typeof(Case)), Is.EqualTo(DataClassification.Confidential));
            Assert.That(Classifications.Of(typeof(CaseNote)), Is.EqualTo(DataClassification.Confidential));
            Assert.That(Classifications.Of(typeof(CaseEvent)), Is.EqualTo(DataClassification.Internal));
            Assert.That(Classifications.Of(typeof(Caseline.Domain.Auditing.AuditRecord)), Is.EqualTo(DataClassification.Confidential));
            Assert.That(Classifications.ComplainantDetails, Is.EqualTo(DataClassification.Confidential));
            Assert.That(Classifications.CaseNotes, Is.EqualTo(DataClassification.Confidential));
            Assert.That(Classifications.CaseStatusCounts, Is.EqualTo(DataClassification.Open));
        });
    }
}
