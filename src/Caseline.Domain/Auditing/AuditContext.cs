namespace Caseline.Domain.Auditing;

/// <summary>
/// Who caused an event, where in the system it happened, and where the request
/// came from. The web layer builds one per request.
/// </summary>
/// <param name="ActorId">The signed-in user's ID, or <see cref="Anonymous"/> or <see cref="SystemActor"/>.</param>
/// <param name="Location">Where the event occurred, for example the page path "/Cases/Assign".</param>
/// <param name="Source">Where the request came from, for example the client IP address.</param>
public sealed record AuditContext(string ActorId, string Location, string Source)
{
    public const string Anonymous = "anonymous";
    public const string SystemActor = "system";
}
