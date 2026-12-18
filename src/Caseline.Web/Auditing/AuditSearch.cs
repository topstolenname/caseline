using System.ComponentModel.DataAnnotations;
using Caseline.Domain.Auditing;
using Caseline.Web.Validation;
using Microsoft.EntityFrameworkCore;

namespace Caseline.Web.Auditing;

/// <summary>How audit search results are ordered. Records with the same key stay in time order (AU-7 item 2).</summary>
public enum AuditSort
{
    NewestFirst = 0,
    OldestFirst = 1,
    EventType = 2,
    Actor = 3,
}

/// <summary>
/// The auditor's search (REQ-18, AU-7(1)): filter by time, event type, outcome,
/// person and subject, then sort. It only ever reads: the query is built with
/// AsNoTracking, and the app's database login cannot change audit records anyway (REQ-17).
/// </summary>
public sealed class AuditSearch
{
    public const int PageSize = 50;
    public const int ExportLimit = 10_000;

    /// <summary>Earliest day to include (UTC, inclusive).</summary>
    public DateOnly? From { get; set; }

    /// <summary>Latest day to include (UTC, inclusive).</summary>
    public DateOnly? To { get; set; }

    [StringLength(AuditRecord.EventTypeMaxLength, ErrorMessage = "Event types are at most 100 characters.")]
    [RegularExpression(@"^[A-Za-z0-9.]*\z", ErrorMessage = "Event types use letters, digits and dots only, for example Case. or SignIn.Failed.")]
    public string? EventType { get; set; }

    public AuditOutcome? Outcome { get; set; }

    /// <summary>A staff user name, or an actor id such as "anonymous" or "system".</summary>
    [StringLength(AuditRecord.ActorIdMaxLength, ErrorMessage = "A user name or id is at most 64 characters.")]
    [PlainText]
    public string? Actor { get; set; }

    /// <summary>Part of a subject id, such as a case or complaint reference number.</summary>
    [StringLength(AuditRecord.SubjectIdMaxLength, ErrorMessage = "A subject is at most 64 characters.")]
    [PlainText]
    public string? Subject { get; set; }

    public AuditSort Sort { get; set; }

    [Range(1, 100_000, ErrorMessage = "Page numbers start at 1.")]
    public int Page { get; set; } = 1;

    /// <summary>Checks that need more than one field, or an allowed value. Returns problems as (field, message).</summary>
    public IEnumerable<(string Field, string Message)> Problems()
    {
        if (From is { } from && To is { } to && from > to)
        {
            yield return (nameof(To), "The 'to' date must be on or after the 'from' date.");
        }

        if (Outcome is { } outcome && !Enum.IsDefined(outcome))
        {
            yield return (nameof(Outcome), "Choose an outcome from the list.");
        }

        if (!Enum.IsDefined(Sort))
        {
            yield return (nameof(Sort), "Choose a sort order from the list.");
        }
    }

    /// <summary>
    /// Applies the filters and sort. <paramref name="actorIds"/> are the ids the
    /// Actor box matched (a user name resolves to that user's id).
    /// </summary>
    public IQueryable<AuditRecord> Apply(IQueryable<AuditRecord> records, IReadOnlyCollection<string>? actorIds)
    {
        var query = records.AsNoTracking();
        if (From is { } from)
        {
            var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            query = query.Where(a => a.OccurredAtUtc >= start);
        }

        // The last possible date has no "next day" to stop before, so it means "no upper limit".
        if (To is { } to && to < DateOnly.MaxValue)
        {
            var end = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            query = query.Where(a => a.OccurredAtUtc < end);
        }

        if (!string.IsNullOrWhiteSpace(EventType))
        {
            // "Case." finds every case event; "SignIn.Failed" finds just that one.
            query = query.Where(a => a.EventType.StartsWith(EventType.Trim()));
        }

        if (Outcome is { } outcome)
        {
            query = query.Where(a => a.Outcome == outcome);
        }

        if (actorIds is not null)
        {
            query = query.Where(a => actorIds.Contains(a.ActorId));
        }

        if (!string.IsNullOrWhiteSpace(Subject))
        {
            query = query.Where(a => a.SubjectId != null && a.SubjectId.Contains(Subject.Trim()));
        }

        return Sort switch
        {
            AuditSort.OldestFirst => query.OrderBy(a => a.OccurredAtUtc).ThenBy(a => a.Id),
            AuditSort.EventType => query.OrderBy(a => a.EventType).ThenByDescending(a => a.OccurredAtUtc).ThenByDescending(a => a.Id),
            AuditSort.Actor => query.OrderBy(a => a.ActorId).ThenByDescending(a => a.OccurredAtUtc).ThenByDescending(a => a.Id),
            _ => query.OrderByDescending(a => a.OccurredAtUtc).ThenByDescending(a => a.Id),
        };
    }

    /// <summary>A short, bounded description of the search, for the auditor's own audit record.</summary>
    public string Describe() =>
        $"From={From:yyyy-MM-dd} To={To:yyyy-MM-dd} EventType={EventType} Outcome={Outcome} Actor={Actor} Subject={Subject} Sort={Sort} Page={Page}";
}
