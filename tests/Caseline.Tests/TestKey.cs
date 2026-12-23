using Caseline.Web.Encryption;

namespace Caseline.Tests;

/// <summary>The encryption key every test uses (REQ-24). Random for each run, and never used for real data.</summary>
internal static class TestKey
{
    private static readonly byte[] Key = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);

    /// <summary>The key as the app reads it from configuration.</summary>
    public static readonly string Setting = Convert.ToBase64String(Key);

    public static readonly FieldCipher Cipher = new(Key);
}
