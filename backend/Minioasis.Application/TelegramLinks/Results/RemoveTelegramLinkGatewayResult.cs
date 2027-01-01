using Minioasis.Application.TelegramLinks.Outcomes;

namespace Minioasis.Application.TelegramLinks.Results;

/// <summary>
/// The outcome of a removal, with the number of the patron whose link was removed.
/// </summary>
public sealed record RemoveTelegramLinkGatewayResult
{
    private RemoveTelegramLinkGatewayResult(RemoveTelegramLinkOutcome outcome, int? patronNumber)
    {
        Outcome = outcome;
        PatronNumber = patronNumber;
    }

    public static RemoveTelegramLinkGatewayResult NotFound { get; } = new(RemoveTelegramLinkOutcome.NotFound, null);

    public static RemoveTelegramLinkGatewayResult Unavailable { get; } = new(RemoveTelegramLinkOutcome.Unavailable, null);

    public RemoveTelegramLinkOutcome Outcome
    {
        get;
    }

    /// <summary>The patron's number, which only <see cref="RemoveTelegramLinkOutcome.Removed"/> has.</summary>
    public int? PatronNumber
    {
        get;
    }

    public static RemoveTelegramLinkGatewayResult Removed(int patronNumber) => new(RemoveTelegramLinkOutcome.Removed, patronNumber);
}
