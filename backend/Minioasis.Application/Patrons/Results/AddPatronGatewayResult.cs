using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Patrons.Results;

/// <summary>
/// The gateway's answer to a create: the patron when it was added, otherwise the outcome.
/// </summary>
public sealed class AddPatronGatewayResult
{
    private AddPatronGatewayResult(AddPatronOutcome outcome, AddedPatron? patron)
    {
        Outcome = outcome;
        Patron = patron;
    }

    public AddPatronOutcome Outcome
    {
        get;
    }

    public AddedPatron? Patron
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Patron))]
    public bool IsAdded => Outcome == AddPatronOutcome.Added;

    public static AddPatronGatewayResult Added(AddedPatron patron)
    {
        ArgumentNullException.ThrowIfNull(patron);
        return new AddPatronGatewayResult(AddPatronOutcome.Added, patron);
    }

    public static AddPatronGatewayResult Failed(AddPatronOutcome outcome)
    {
        if (outcome == AddPatronOutcome.Added || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new AddPatronGatewayResult(outcome, null);
    }
}
