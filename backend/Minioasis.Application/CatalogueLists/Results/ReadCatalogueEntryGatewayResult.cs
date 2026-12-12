using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Outcomes;

namespace Minioasis.Application.CatalogueLists.Results;

/// <summary>
/// The gateway's answer to the read of one entry before it is removed: the list that the entry belongs to when it was
/// found, otherwise the outcome.
/// </summary>
public sealed class ReadCatalogueEntryGatewayResult
{
    private ReadCatalogueEntryGatewayResult(ReadCatalogueEntryOutcome outcome, CatalogueList? list)
    {
        Outcome = outcome;
        List = list;
    }

    public ReadCatalogueEntryOutcome Outcome
    {
        get;
    }

    /// <summary>
    /// The catalogue list that the entry belongs to, or <c>null</c> when the library system holds the entry in none of
    /// them, or when it was not found.
    /// </summary>
    public CatalogueList? List
    {
        get;
    }

    public bool IsFound => Outcome == ReadCatalogueEntryOutcome.Found;

    public static ReadCatalogueEntryGatewayResult Found(CatalogueList? list) =>
        new(ReadCatalogueEntryOutcome.Found, list);

    public static ReadCatalogueEntryGatewayResult Failed(ReadCatalogueEntryOutcome outcome)
    {
        if (outcome == ReadCatalogueEntryOutcome.Found || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new ReadCatalogueEntryGatewayResult(outcome, null);
    }
}
