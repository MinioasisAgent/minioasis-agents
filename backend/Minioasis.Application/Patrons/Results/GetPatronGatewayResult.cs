using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Responses;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Patrons.Results;

/// <summary>
/// The gateway's answer to a read: the patron's record when it was found, otherwise the outcome.
/// </summary>
public sealed class GetPatronGatewayResult
{
    private GetPatronGatewayResult(GetPatronOutcome outcome, GetPatronResponse? patron)
    {
        Outcome = outcome;
        Patron = patron;
    }

    public GetPatronOutcome Outcome
    {
        get;
    }

    public GetPatronResponse? Patron
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Patron))]
    public bool IsFound => Outcome == GetPatronOutcome.Found;

    public static GetPatronGatewayResult Found(GetPatronResponse patron)
    {
        ArgumentNullException.ThrowIfNull(patron);
        return new GetPatronGatewayResult(GetPatronOutcome.Found, patron);
    }

    public static GetPatronGatewayResult Failed(GetPatronOutcome outcome)
    {
        if (outcome == GetPatronOutcome.Found || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new GetPatronGatewayResult(outcome, null);
    }
}
