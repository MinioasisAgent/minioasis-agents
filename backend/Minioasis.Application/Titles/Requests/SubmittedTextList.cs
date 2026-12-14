namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// An array field of a request as the client sent it, not yet validated: absent (missing or null), an array of texts,
/// or a value of another type, which is never valid (brief 032, part 3). An array that holds anything but texts is of
/// another type.
/// </summary>
public sealed class SubmittedTextList
{
    private SubmittedTextList(IReadOnlyList<string>? texts, bool isWrongType)
    {
        Texts = texts;
        IsWrongType = isWrongType;
    }

    /// <summary>The field is missing or null.</summary>
    public static SubmittedTextList Absent { get; } = new(null, isWrongType: false);

    /// <summary>The field is not an array, or the array holds a value that is not a text.</summary>
    public static SubmittedTextList WrongType { get; } = new(null, isWrongType: true);

    /// <summary>The texts, exactly as the client sent them, in its order. Null when the field is absent or of the wrong type.</summary>
    public IReadOnlyList<string>? Texts
    {
        get;
    }

    public bool IsWrongType
    {
        get;
    }

    public static SubmittedTextList Of(IReadOnlyList<string> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return new SubmittedTextList(texts, isWrongType: false);
    }
}
