namespace Minioasis.Application.Titles.Outcomes;

/// <summary>
/// What can happen when the gateway is asked for a title and its copies (brief 013, rule 10), or for the record of a
/// title before an edit (brief 014, rule 8).
/// </summary>
public enum GetTitleOutcome
{
    Found = 1,
    NotFound,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
