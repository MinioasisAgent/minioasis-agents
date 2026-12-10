using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Patrons.Results;

/// <summary>
/// The gateway's answer to the read before an edit: the patron when it was found, otherwise the outcome.
/// </summary>
public sealed class StoredPatronGatewayResult
{
    private StoredPatronGatewayResult(GetPatronOutcome outcome, StoredPatron? patron)
    {
        Outcome = outcome;
        Patron = patron;
    }

    public GetPatronOutcome Outcome
    {
        get;
    }

    public StoredPatron? Patron
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Patron))]
    public bool IsFound => Outcome == GetPatronOutcome.Found;

    public static StoredPatronGatewayResult Found(StoredPatron patron)
    {
        ArgumentNullException.ThrowIfNull(patron);
        return new StoredPatronGatewayResult(GetPatronOutcome.Found, patron);
    }

    public static StoredPatronGatewayResult Failed(GetPatronOutcome outcome)
    {
        if (outcome == GetPatronOutcome.Found || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new StoredPatronGatewayResult(outcome, null);
    }
}
