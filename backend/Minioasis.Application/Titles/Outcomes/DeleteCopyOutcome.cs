namespace Minioasis.Application.Titles.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to delete a copy (brief 014, rule 6).
/// </summary>
public enum DeleteCopyOutcome
{
    Deleted = 1,

    /// <summary>The copy is on loan.</summary>
    OnLoan,

    /// <summary>The copy is reserved, or waiting for a reader.</summary>
    Reserved,

    /// <summary>The library system refused the deletion for another reason.</summary>
    Refused,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
