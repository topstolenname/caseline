using System.Security.Claims;
using Caseline.Domain.Auditing;

namespace Caseline.Web.Auditing;

/// <summary>Supplies the who, where and source for audit records being written now.</summary>
public interface IAuditContextProvider
{
    AuditContext Current { get; }
}

/// <summary>
/// Takes the audit context from the current web request (REQ-15): the signed-in
/// user's ID (or "anonymous"), the page path, and the client's IP address.
/// Outside a request, for example in a startup task, the actor is "system".
/// </summary>
public sealed class HttpAuditContextProvider(IHttpContextAccessor accessor) : IAuditContextProvider
{
    public AuditContext Current
    {
        get
        {
            var http = accessor.HttpContext;
            if (http is null)
            {
                return new AuditContext(AuditContext.SystemActor, "background", Environment.MachineName);
            }

            var userId = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
            return new AuditContext(
                string.IsNullOrEmpty(userId) ? AuditContext.Anonymous : userId,
                http.Request.Path.Value ?? "/",
                // Behind a reverse proxy this is the proxy's address unless forwarded headers are configured.
                http.Connection.RemoteIpAddress?.ToString() ?? "unknown");
        }
    }
}

/// <summary>A fixed context, for command-line tools and tests.</summary>
public sealed class FixedAuditContextProvider(AuditContext context) : IAuditContextProvider
{
    public AuditContext Current { get; } = context;
}
