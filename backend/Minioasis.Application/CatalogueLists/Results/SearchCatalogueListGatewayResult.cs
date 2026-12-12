using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.CatalogueLists.Results;

/// <summary>
/// The gateway's answer to a search of a catalogue list: the number of all matching entries and those of the page when
/// they were read, otherwise the outcome.
/// </summary>
public sealed class SearchCatalogueListGatewayResult
{
    private SearchCatalogueListGatewayResult(ListOutcome outcome, int total, IReadOnlyList<CatalogueEntry>? entries)
    {
        Outcome = outcome;
        Total = total;
        Entries = entries;
    }

    public ListOutcome Outcome
    {
        get;
    }

    /// <summary>The number of all matching entries, which can be more than the entries of the page.</summary>
    public int Total
    {
        get;
    }

    public IReadOnlyList<CatalogueEntry>? Entries
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Entries))]
    public bool IsListed => Outcome == ListOutcome.Listed;

    public static SearchCatalogueListGatewayResult Listed(int total, IReadOnlyList<CatalogueEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentOutOfRangeException.ThrowIfLessThan(total, entries.Count);
        return new SearchCatalogueListGatewayResult(ListOutcome.Listed, total, entries);
    }

    public static SearchCatalogueListGatewayResult Failed(ListOutcome outcome)
    {
        if (outcome == ListOutcome.Listed || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new SearchCatalogueListGatewayResult(outcome, 0, null);
    }
}
