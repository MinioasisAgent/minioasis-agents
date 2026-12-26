using Minioasis.Application.Returns.Models;

namespace Minioasis.Application.Reservations.Results;

/// <summary>
/// The gateway's answer to Set aside (brief 023, part 3, rule 11): whether the library system set the copy aside, and
/// for whom.
/// </summary>
public sealed class SetAsideCopyGatewayResult
{
    private static readonly SetAsideCopyGatewayResult NotSetAsideResult = new(false, null);

    private SetAsideCopyGatewayResult(bool isSetAside, ReturnPatron? patron)
    {
        IsSetAside = isSetAside;
        Patron = patron;
    }

    public bool IsSetAside
    {
        get;
    }

    /// <summary>The patron for whom the copy is set aside, or <c>null</c> when the answer names none.</summary>
    public ReturnPatron? Patron
    {
        get;
    }

    /// <summary>The library system checked the copy in and found no reservation, or refused the check-in.</summary>
    public static SetAsideCopyGatewayResult NotSetAside => NotSetAsideResult;

    public static SetAsideCopyGatewayResult SetAsideFor(ReturnPatron? patron) => new(true, patron);
}
