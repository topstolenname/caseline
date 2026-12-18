using System.ComponentModel.DataAnnotations;

namespace Caseline.Web.Validation;

/// <summary>
/// REQ-20 (SI-10, character set): refuses control characters such as NUL or
/// escape codes. Line breaks and tabs are allowed only where
/// <see cref="AllowLineBreaks"/> is true, for long text such as a narrative.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class PlainTextAttribute : ValidationAttribute
{
    public bool AllowLineBreaks { get; init; }

    public override bool IsValid(object? value) =>
        value is not string text
        || text.All(c => !char.IsControl(c) || (AllowLineBreaks && c is '\r' or '\n' or '\t'));

    public override string FormatErrorMessage(string name) =>
        ErrorMessage ?? "Remove special control characters from this field.";
}
