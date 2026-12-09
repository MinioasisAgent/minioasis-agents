namespace Minioasis.Application.Titles.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to create a copy of a title (brief 013, rule 10).
/// </summary>
public enum AddCopyOutcome
{
    Added = 1,
    TitleNotFound,
    BarcodeInUse,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
