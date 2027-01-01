using Minioasis.Application.Patrons.Models;

namespace Minioasis.Api.Patrons.Bodies;

/// <summary>
/// The JSON value of <c>stoppedAt</c> in the schemas <c>Patron</c> and <c>TerminationResult</c> of
/// <c>contracts/minioasis.openapi.json</c>.
/// </summary>
internal static class MoneyStepValue
{
    public static string? Of(MoneyStep? step) => step switch
    {
        null => null,
        MoneyStep.Deposit => "deposit",
        MoneyStep.Payment => "payment",
        _ => throw new ArgumentOutOfRangeException(nameof(step), step, "No such step."),
    };
}
