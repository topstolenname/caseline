namespace Caseline.Domain.Auditing;

/// <summary>
/// One entry in the audit trail. Records are only ever added: nothing in the
/// app updates or deletes them (REQ-17), and the database login used by the
/// app has no permission to.
///
/// The fields answer the six questions in ENT-201 AU-3 (REQ-15):
/// what (<see cref="EventType"/>), when (<see cref="OccurredAtUtc"/>),
/// where (<see cref="Location"/>), source (<see cref="Source"/>),
/// outcome (<see cref="Outcome"/>), and who or what was involved
/// (<see cref="ActorId"/>, <see cref="SubjectType"/>, <see cref="SubjectId"/>).
/// </summary>
public sealed class AuditRecord
{
    public const int EventTypeMaxLength = 100;
    public const int ActorIdMaxLength = 64;
    public const int LocationMaxLength = 200;
    public const int SourceMaxLength = 64;
    public const int SubjectTypeMaxLength = 50;
    public const int SubjectIdMaxLength = 64;
    public const int DetailsMaxLength = 500;

    // Used by Entity Framework when reading records back.
    private AuditRecord()
    {
    }

    public long Id { get; private set; }

    /// <summary>What type of event occurred, for example "Case.Assigned".</summary>
    public string EventType { get; private set; } = "";

    /// <summary>When it occurred, always stored with a UTC offset of zero (REQ-16).</summary>
    public DateTimeOffset OccurredAtUtc { get; private set; }

    public string Location { get; private set; } = "";

    public string Source { get; private set; } = "";

    public AuditOutcome Outcome { get; private set; }

    /// <summary>The user (or "anonymous" or "system") who caused the event.</summary>
    public string ActorId { get; private set; } = "";

    /// <summary>The kind of thing the event was about, for example "Case".</summary>
    public string? SubjectType { get; private set; }

    /// <summary>Which one, for example a case reference number.</summary>
    public string? SubjectId { get; private set; }

    /// <summary>
    /// A short, bounded note. Never passwords, MFA codes, session tokens or
    /// complaint narrative (REQ-37).
    /// </summary>
    public string? Details { get; private set; }

    public static AuditRecord Create(
        string eventType,
        AuditOutcome outcome,
        AuditContext context,
        DateTimeOffset occurredAt,
        string? subjectType = null,
        string? subjectId = null,
        string? details = null)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (string.IsNullOrWhiteSpace(eventType) || eventType.Length > EventTypeMaxLength
            || !eventType.All(c => char.IsAsciiLetterOrDigit(c) || c == '.'))
        {
            // Event types come from code, never from users, so a bad one is a programming error.
            throw new ArgumentException("Event type must be 1-100 ASCII letters, digits or dots.", nameof(eventType));
        }

        if (!Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome));
        }

        // Bound first, then check: an actor made only of control characters
        // would otherwise pass the check and be stored as an empty string.
        var actorId = AuditText.Bound(context.ActorId, ActorIdMaxLength);
        if (string.IsNullOrEmpty(actorId))
        {
            throw new ArgumentException("Every audit record must name an actor.", nameof(context));
        }

        return new AuditRecord
        {
            EventType = eventType,
            Outcome = outcome,
            OccurredAtUtc = occurredAt.ToUniversalTime(),
            ActorId = actorId,
            Location = AuditText.Bound(context.Location, LocationMaxLength) ?? "",
            Source = AuditText.Bound(context.Source, SourceMaxLength) ?? "",
            SubjectType = AuditText.Bound(subjectType, SubjectTypeMaxLength),
            SubjectId = AuditText.Bound(subjectId, SubjectIdMaxLength),
            Details = AuditText.Bound(details, DetailsMaxLength),
        };
    }
}
