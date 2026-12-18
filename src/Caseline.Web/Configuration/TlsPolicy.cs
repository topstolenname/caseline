using System.Security.Authentication;

namespace Caseline.Web.Configuration;

/// <summary>REQ-22 (SC-8, KITS 5515): only TLS 1.2 and TLS 1.3 are accepted.</summary>
public static class TlsPolicy
{
    public const SslProtocols AllowedProtocols = SslProtocols.Tls12 | SslProtocols.Tls13;
}
