namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The copy statuses that the advanced title search offers, each a single field of the copy (brief 025, part 3,
/// rule 6; decision 7).
/// </summary>
public enum CopyStatusFilter
{
    /// <summary>The copy is on loan.</summary>
    CheckedOut = 1,

    /// <summary>The copy has a lost status.</summary>
    Lost,

    /// <summary>The copy has a withdrawn status.</summary>
    Withdrawn,

    /// <summary>The copy has a damaged status.</summary>
    Damaged,

    /// <summary>The copy has a not-for-loan status.</summary>
    NotForLoan,
}
