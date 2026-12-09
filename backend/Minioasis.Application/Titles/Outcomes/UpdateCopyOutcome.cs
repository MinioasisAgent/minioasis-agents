namespace Minioasis.Application.Titles.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to change a copy's barcode and shelf mark (brief 014, rule 5).
/// </summary>
public enum UpdateCopyOutcome
{
    Updated = 1,
    CopyNotFound,
    BarcodeInUse,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
