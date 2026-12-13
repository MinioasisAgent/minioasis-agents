using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Outcomes;

namespace Minioasis.Application.CatalogueLists.Results;

/// <summary>
/// The gateway's answer to the read of one entry before it is renamed or removed: the entry's name and the list that it
/// belongs to when it was found, otherwise the outcome.
/// </summary>
public sealed class ReadCatalogueEntryGatewayResult
{
    private ReadCatalogueEntryGatewayResult(ReadCatalogueEntryOutcome outcome, CatalogueList? list, string? name)
    {
        Outcome = outcome;
        List = list;
        Name = name;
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

    /// <summary>The entry's name, spelled as the library system holds it, when it was found; otherwise <c>null</c>.</summary>
    public string? Name
    {
        get;
    }

    public bool IsFound => Outcome == ReadCatalogueEntryOutcome.Found;

    public static ReadCatalogueEntryGatewayResult Found(CatalogueList? list, string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return new ReadCatalogueEntryGatewayResult(ReadCatalogueEntryOutcome.Found, list, name);
    }

    public static ReadCatalogueEntryGatewayResult Failed(ReadCatalogueEntryOutcome outcome)
    {
        if (outcome == ReadCatalogueEntryOutcome.Found || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new ReadCatalogueEntryGatewayResult(outcome, null, null);
    }
}
