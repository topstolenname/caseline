namespace Caseline.Domain.Cases;

/// <summary>
/// One entry in a case's history (REQ-26: "traced"). The summary never
/// contains complaint narrative or note text, only what happened.
/// </summary>
public sealed class CaseEvent
{
    public const int SummaryMaxLength = 300;

    private CaseEvent()
    {
    }

    internal CaseEvent(CaseEventKind kind, string actorId, DateTimeOffset now, string summary, string? subjectUserId = null)
    {
        Kind = kind;
        ActorId = actorId;
        OccurredAtUtc = now.ToUniversalTime();
        Summary = summary.Length <= SummaryMaxLength ? summary : summary[..SummaryMaxLength];
        SubjectUserId = subjectUserId;
    }

    public int Id { get; private set; }

    public int CaseId { get; private set; }

    public CaseEventKind Kind { get; private set; }

    public DateTimeOffset OccurredAtUtc { get; private set; }

    /// <summary>Who did it.</summary>
    public string ActorId { get; private set; } = "";

    /// <summary>The user it was about, for example the investigator a case was assigned to.</summary>
    public string? SubjectUserId { get; private set; }

    public string Summary { get; private set; } = "";
}
