using Minioasis.Application.CatalogueLists.Outcomes;

namespace Minioasis.Application.CatalogueLists.Results;

/// <summary>
/// The gateway's answer to the creation of an entry: the new entry's number, otherwise the outcome.
/// </summary>
public sealed class AddCatalogueEntryGatewayResult
{
    private AddCatalogueEntryGatewayResult(AddCatalogueEntryOutcome outcome, int entryId)
    {
        Outcome = outcome;
        EntryId = entryId;
    }

    public AddCatalogueEntryOutcome Outcome
    {
        get;
    }

    /// <summary>The new entry's number in the library system, positive when the entry was added, otherwise 0.</summary>
    public int EntryId
    {
        get;
    }

    public bool IsAdded => Outcome == AddCatalogueEntryOutcome.Added;

    public static AddCatalogueEntryGatewayResult Added(int entryId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(entryId);
        return new AddCatalogueEntryGatewayResult(AddCatalogueEntryOutcome.Added, entryId);
    }

    public static AddCatalogueEntryGatewayResult Failed(AddCatalogueEntryOutcome outcome)
    {
        if (outcome == AddCatalogueEntryOutcome.Added || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new AddCatalogueEntryGatewayResult(outcome, 0);
    }
}
