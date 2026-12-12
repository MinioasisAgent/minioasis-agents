namespace Minioasis.Application.Shared.Models;

/// <summary>
/// A pair of dates of an advanced search, "from" and "to", both included; either may be absent (brief 025, part 3,
/// rule 2). A range in which both are absent is not filled.
/// </summary>
public sealed record SearchDateRange(DateOnly? From, DateOnly? To)
{
    /// <summary>A range that is not filled.</summary>
    public static SearchDateRange None { get; } = new(null, null);

    /// <summary>Whether at least one of the two dates is given.</summary>
    public bool IsFilled => From is not null || To is not null;

    /// <summary>Whether both dates are given and the first is after the second.</summary>
    public bool IsReversed => From > To;
}
