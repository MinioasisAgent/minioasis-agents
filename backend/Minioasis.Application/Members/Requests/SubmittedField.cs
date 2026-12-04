namespace Minioasis.Application.Members.Requests;

/// <summary>
/// One field of a request as the client sent it, not yet validated: absent (missing or null), a text, or a value of
/// another type, which is never valid (brief 003, part 3).
/// </summary>
public sealed class SubmittedField
{
    private SubmittedField(string? text, bool isWrongType)
    {
        Text = text;
        IsWrongType = isWrongType;
    }

    /// <summary>The field is missing or null.</summary>
    public static SubmittedField Absent { get; } = new(null, isWrongType: false);

    /// <summary>The field holds a value that is not a text, such as a number.</summary>
    public static SubmittedField WrongType { get; } = new(null, isWrongType: true);

    /// <summary>The text, exactly as the client sent it. Null when the field is absent or of the wrong type.</summary>
    public string? Text
    {
        get;
    }

    public bool IsWrongType
    {
        get;
    }

    public static SubmittedField Of(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new SubmittedField(text, isWrongType: false);
    }
}
