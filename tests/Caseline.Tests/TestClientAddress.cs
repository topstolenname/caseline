using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Caseline.Tests;

/// <summary>
/// The in-memory test server gives requests no client address. This gives every
/// request 192.0.2.1 (a documentation address), as Kestrel would give a real one.
/// </summary>
internal sealed class TestClientAddress : IStartupFilter
{
    public static readonly IPAddress Address = IPAddress.Parse("192.0.2.1");

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, nextMiddleware) =>
        {
            context.Connection.RemoteIpAddress ??= Address;
            return nextMiddleware(context);
        });
        next(app);
    };
}
