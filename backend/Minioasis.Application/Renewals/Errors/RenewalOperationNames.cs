namespace Minioasis.Application.Renewals.Errors;

/// <summary>
/// The operation names that the log carries with every failure of the renewal capability.
/// </summary>
public static class RenewalOperationNames
{
    public const string Renew = "renewals.renew";
    public const string RenewByBarcode = "renewals.renew_by_barcode";
}
