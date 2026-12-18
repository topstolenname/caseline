namespace Caseline.Domain.Auditing;

/// <summary>
/// Makes text safe to store in an audit record (REQ-37): control characters,
/// including line breaks, are replaced so one record cannot pretend to be two,
/// and the result is cut to a maximum length.
/// </summary>
public static class AuditText
{
    public const string TruncationMarker = "...";

    public static string? Bound(string? value, int maxLength)
    {
        if (maxLength <= TruncationMarker.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(maxLength));
        }

        if (value is null)
        {
            return null;
        }

        var chars = value.Select(c => char.IsControl(c) ? ' ' : c).ToArray();
        var cleaned = new string(chars).Trim();

        if (cleaned.Length <= maxLength)
        {
            return cleaned;
        }

        return cleaned[..(maxLength - TruncationMarker.Length)] + TruncationMarker;
    }
}
