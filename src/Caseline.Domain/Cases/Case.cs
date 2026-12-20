using Caseline.Domain.Complaints;

namespace Caseline.Domain.Cases;

/// <summary>
/// A case, opened by intake from a public complaint. Every change goes through
/// a method here, which checks that the change is allowed from the current
/// status and by this person, and adds an entry to the case history (REQ-26).
/// Which <em>roles</em> may call each method is checked by <see cref="CaseAccess"/>.
///
///   New --route--> InTriage --assign--> Assigned --start review--> InReview
///   InReview --request response--> AwaitingResponse --record response--> InReview
///   InReview --propose closure--> PendingClosure --approve--> Closed
///                                 PendingClosure --return--> InReview
///   (A case can be reassigned at any point before PendingClosure.)
/// </summary>
public sealed class Case
{
    public const int ReferenceNumberLength = 13; // "K-2026-" + 6 characters

    private readonly List<CaseEvent> _events = [];
    private readonly List<CaseNote> _notes = [];

    private Case()
    {
    }

    public int Id { get; private set; }

    public string ReferenceNumber { get; private set; } = "";

    public int ComplaintId { get; private set; }

    public Complaint Complaint { get; private set; } = null!;

    public CaseCategory Category { get; private set; }

    public CaseUnit? Unit { get; private set; }

    public CaseStatus Status { get; private set; }

    public string? AssignedInvestigatorId { get; private set; }

    public CaseDisposition? ProposedDisposition { get; private set; }

    public string? ClosureProposedById { get; private set; }

    public string? ClosedById { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? ClosedAtUtc { get; private set; }

    /// <summary>
    /// How many changes the case has had, including notes: one per history entry.
    /// Every change increases it, which also updates the case row, so
    /// <see cref="RowVersion"/> changes too and a page opened before a note was
    /// added is out of date. (A time stamp would not do: two changes can share one.)
    /// </summary>
    public int Revision { get; private set; }

    /// <summary>Changes on every save, so two people cannot overwrite each other's change unnoticed.</summary>
    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyList<CaseEvent> Events => _events;

    public IReadOnlyList<CaseNote> Notes => _notes;

    /// <summary>The most recent history entry: the one the caller's audit record describes.</summary>
    public CaseEvent LastEvent => _events[^1];

    /// <summary>Intake opens a case for a complaint and classifies it (REQ-26: "creating").</summary>
    public static Case Open(Complaint complaint, string referenceNumber, CaseCategory category, string actorId, DateTimeOffset now)
    {
        if (referenceNumber.Length != ReferenceNumberLength)
        {
            throw new ArgumentException("Reference number has the wrong length.", nameof(referenceNumber));
        }

        if (!Enum.IsDefined(category))
        {
            throw new CaseRuleException("Choose a category from the list.");
        }

        complaint.MarkCaseOpened();
        var created = new Case
        {
            ReferenceNumber = referenceNumber,
            Complaint = complaint,
            Category = category,
            Status = CaseStatus.New,
            CreatedAtUtc = now.ToUniversalTime(),
            Revision = 1,
        };
        created._events.Add(new CaseEvent(CaseEventKind.Opened, actorId, now,
            $"Case opened from complaint {complaint.ReferenceNumber}; category {category}."));
        return created;
    }

    /// <summary>Intake routes the case to a unit (REQ-26: "routing").</summary>
    public void Route(CaseUnit unit, string actorId, DateTimeOffset now)
    {
        RequireStatus("route", CaseStatus.New);
        if (!Enum.IsDefined(unit))
        {
            throw new CaseRuleException("Choose a unit from the list.");
        }

        Unit = unit;
        ChangeStatus(CaseStatus.InTriage, CaseEventKind.Routed, actorId, now, $"Routed to {unit}.");
    }

    /// <summary>A supervisor assigns (or reassigns) an investigator (REQ-26: "assignment").</summary>
    public void Assign(string investigatorId, string investigatorName, string actorId, DateTimeOffset now)
    {
        RequireStatus("assign", CaseStatus.InTriage, CaseStatus.Assigned, CaseStatus.InReview, CaseStatus.AwaitingResponse);
        if (investigatorId == AssignedInvestigatorId)
        {
            throw new CaseRuleException("The case is already assigned to that investigator.");
        }

        AssignedInvestigatorId = investigatorId;
        ChangeStatus(CaseStatus.Assigned, CaseEventKind.Assigned, actorId, now,
            $"Assigned to {investigatorName}.", subjectUserId: investigatorId);
    }

    public void StartReview(string actorId, DateTimeOffset now)
    {
        RequireStatus("start review on", CaseStatus.Assigned);
        RequireAssignedInvestigator(actorId);
        ChangeStatus(CaseStatus.InReview, CaseEventKind.ReviewStarted, actorId, now, "Review started.");
    }

    public void RequestResponse(string actorId, DateTimeOffset now)
    {
        RequireStatus("request a response on", CaseStatus.InReview);
        RequireAssignedInvestigator(actorId);
        ChangeStatus(CaseStatus.AwaitingResponse, CaseEventKind.ResponseRequested, actorId, now,
            "Response requested from the subject of the complaint.");
    }

    public void RecordResponse(string actorId, DateTimeOffset now)
    {
        RequireStatus("record a response on", CaseStatus.AwaitingResponse);
        RequireAssignedInvestigator(actorId);
        ChangeStatus(CaseStatus.InReview, CaseEventKind.ResponseRecorded, actorId, now, "Response received.");
    }

    /// <summary>The assigned investigator or a supervisor adds a note (KITS 2970: "collaboration among case handlers").</summary>
    public void AddNote(string text, string actorId, bool actorIsSupervisor, DateTimeOffset now)
    {
        if (Status == CaseStatus.Closed)
        {
            throw new CaseRuleException("Notes cannot be added to a closed case.");
        }

        if (!actorIsSupervisor)
        {
            RequireAssignedInvestigator(actorId);
        }

        var trimmed = text.Trim();
        if (trimmed.Length is 0 or > CaseNote.TextMaxLength)
        {
            throw new CaseRuleException($"A note must be 1 to {CaseNote.TextMaxLength} characters.");
        }

        _notes.Add(new CaseNote(actorId, trimmed, now));
        // The history records that a note was added, never what it says.
        _events.Add(new CaseEvent(CaseEventKind.NoteAdded, actorId, now, "Note added."));
        Revision++;
    }

    /// <summary>The assigned investigator proposes closing the case with a disposition.</summary>
    public void ProposeClosure(CaseDisposition disposition, string actorId, DateTimeOffset now)
    {
        RequireStatus("propose closure of", CaseStatus.InReview);
        RequireAssignedInvestigator(actorId);
        if (!Enum.IsDefined(disposition))
        {
            throw new CaseRuleException("Choose a disposition from the list.");
        }

        ProposedDisposition = disposition;
        ClosureProposedById = actorId;
        ChangeStatus(CaseStatus.PendingClosure, CaseEventKind.ClosureProposed, actorId, now,
            $"Closure proposed: {disposition}.");
    }

    /// <summary>
    /// A supervisor approves closure (REQ-26: "closing"). REQ-10 (AC-5): the
    /// approver must not be anyone who investigated the case; see <see cref="Investigated"/>.
    /// </summary>
    public void ApproveClosure(string actorId, DateTimeOffset now)
    {
        RequireStatus("approve closure of", CaseStatus.PendingClosure);
        if (Investigated(actorId))
        {
            throw new CaseRuleException("You investigated this case, so another supervisor must approve its closure.");
        }

        ClosedById = actorId;
        ClosedAtUtc = now.ToUniversalTime();
        ChangeStatus(CaseStatus.Closed, CaseEventKind.Closed, actorId, now, $"Closure approved: {ProposedDisposition}.");
    }

    /// <summary>A supervisor sends a proposed closure back for more work.</summary>
    public void ReturnForMoreWork(string actorId, DateTimeOffset now)
    {
        RequireStatus("return", CaseStatus.PendingClosure);
        ProposedDisposition = null;
        ClosureProposedById = null;
        ChangeStatus(CaseStatus.InReview, CaseEventKind.ClosureReturned, actorId, now, "Proposed closure returned for more work.");
    }

    /// <summary>
    /// True if this user did any of the case's investigative work: was ever
    /// assigned it, proposed its closure, or added a note to it. A note is data
    /// input on the case (AC-5 item 1.b.v), so a supervisor who worked the case
    /// through notes cannot then approve its closure. Assigning, routing and
    /// returning a closure are supervisory decisions, not investigation, so they
    /// do not count.
    /// </summary>
    public bool Investigated(string userId) =>
        userId == AssignedInvestigatorId
        || userId == ClosureProposedById
        || _events.Any(e => e.Kind == CaseEventKind.Assigned && e.SubjectUserId == userId)
        || _events.Any(e => (e.Kind is CaseEventKind.ClosureProposed or CaseEventKind.NoteAdded) && e.ActorId == userId);

    private void RequireStatus(string action, params CaseStatus[] allowed)
    {
        if (!allowed.Contains(Status))
        {
            throw new CaseRuleException($"You cannot {action} a case that is {Status}.");
        }
    }

    private void RequireAssignedInvestigator(string actorId)
    {
        if (actorId != AssignedInvestigatorId)
        {
            throw new CaseRuleException("Only the investigator assigned to this case can do that.");
        }
    }

    private void ChangeStatus(CaseStatus to, CaseEventKind kind, string actorId, DateTimeOffset now, string summary,
        string? subjectUserId = null)
    {
        var from = Status;
        Status = to;
        Revision++;
        _events.Add(new CaseEvent(kind, actorId, now, $"{summary} Status {from} to {to}.", subjectUserId));
    }
}
