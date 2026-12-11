namespace Minioasis.Application.Renewals.Outcomes;

/// <summary>
/// What can happen when the gateway is asked for the item with a barcode.
/// </summary>
public enum FindItemByBarcodeOutcome
{
    Found = 1,
    NotFound,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
