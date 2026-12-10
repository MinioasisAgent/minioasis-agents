namespace Minioasis.Application.Patrons.Errors;

/// <summary>
/// The operation names that the log carries with every failure of the patron type capability (brief 004, part 3).
/// The list of patron types keeps the name <see cref="PatronOperationNames.ListTypes"/> of brief 003.
/// </summary>
public static class PatronTypeOperationNames
{
    public const string Add = "patron_types.add";
    public const string SetLimits = "patron_types.set_limits";
}
