namespace Minioasis.Application.Fines.Errors;

/// <summary>
/// The operation names that the log carries with every failure of the fines capability.
/// </summary>
public static class FineOperationNames
{
    public const string Get = "fines.get";
    public const string ListCharges = "fines.list_charges";
    public const string ListCredits = "fines.list_credits";
    public const string Pay = "fines.pay";
    public const string Waive = "fines.waive";
    public const string Defer = "fines.defer";
    public const string Undefer = "fines.undefer";
}
