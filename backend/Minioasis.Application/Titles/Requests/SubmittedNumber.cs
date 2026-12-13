namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// A number field of a request as the client sent it, not yet validated: absent (missing or null), a number, a number
/// too large for a decimal, or a value of another type, which is never valid (brief 031, rule 1).
/// </summary>
public sealed class SubmittedNumber
{
    private SubmittedNumber(decimal? value, bool isWrongType, bool isOutOfRange)
    {
        Value = value;
        IsWrongType = isWrongType;
        IsOutOfRange = isOutOfRange;
    }

    /// <summary>The field is missing or null.</summary>
    public static SubmittedNumber Absent { get; } = new(null, isWrongType: false, isOutOfRange: false);

    /// <summary>The field holds a value that is not a number, such as a string.</summary>
    public static SubmittedNumber WrongType { get; } = new(null, isWrongType: true, isOutOfRange: false);

    /// <summary>The field holds a number that a decimal cannot hold, such as <c>1e400</c>.</summary>
    public static SubmittedNumber OutOfRange { get; } = new(null, isWrongType: false, isOutOfRange: true);

    /// <summary>The number, exactly as the client sent it. Null unless the field holds a number that a decimal holds.</summary>
    public decimal? Value
    {
        get;
    }

    public bool IsWrongType
    {
        get;
    }

    public bool IsOutOfRange
    {
        get;
    }

    public static SubmittedNumber Of(decimal value) => new(value, isWrongType: false, isOutOfRange: false);
}
