namespace Caseline.Domain.Cases;

/// <summary>A working note on a case. Confidential (REQ-25). Notes are never edited or deleted.</summary>
public sealed class CaseNote
{
    public const int TextMaxLength = 4000;

    private CaseNote()
    {
    }

    internal CaseNote(string authorId, string text, DateTimeOffset now)
    {
        AuthorId = authorId;
        Text = text;
        WrittenAtUtc = now.ToUniversalTime();
    }

    public int Id { get; private set; }

    public int CaseId { get; private set; }

    public string AuthorId { get; private set; } = "";

    public DateTimeOffset WrittenAtUtc { get; private set; }

    public string Text { get; private set; } = "";
}
