using System.Security.Cryptography;

namespace Caseline.Domain.Cases;

/// <summary>
/// Random reference numbers, so nobody can guess other complaints' numbers by
/// counting. The alphabet leaves out look-alike characters (0/O, 1/I/L).
/// </summary>
public static class ReferenceNumbers
{
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    /// <summary>For example "CJ-7KQ2M9XA".</summary>
    public static string NewComplaintReference() => "CJ-" + Random(8);

    /// <summary>For example "K-2026-4TQ9WZ".</summary>
    public static string NewCaseReference(DateTimeOffset now) => $"K-{now.UtcDateTime:yyyy}-{Random(6)}";

    private static string Random(int length) =>
        new(Enumerable.Range(0, length).Select(_ => Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)]).ToArray());
}
