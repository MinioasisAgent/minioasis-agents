using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Shared.Models;

namespace Minioasis.Application.Tests.Patrons.TestDoubles;

internal sealed class FakeSearchPatronsGateway(SearchPatronsGatewayResult result) : ISearchPatronsGateway
{
    private int calls;

    public int Calls => calls;

    public PatronSearch? LastSearch
    {
        get; private set;
    }

    /// <summary>The last advanced search of brief 025.</summary>
    public PatronAdvancedSearch? LastAdvancedSearch
    {
        get; private set;
    }

    public IReadOnlyCollection<string>? LastExcludedCategoryCodes
    {
        get; private set;
    }

    public PatronOrder? LastOrder
    {
        get; private set;
    }

    public ListPage? LastPage
    {
        get; private set;
    }

    public Task<SearchPatronsGatewayResult> SearchPatronsAsync(
        PatronSearch search,
        IReadOnlyCollection<string> excludedCategoryCodes,
        PatronOrder order,
        ListPage page,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastSearch = search;
        LastExcludedCategoryCodes = excludedCategoryCodes;
        LastOrder = order;
        LastPage = page;
        return Task.FromResult(result);
    }

    public Task<SearchPatronsGatewayResult> SearchPatronsAsync(
        PatronAdvancedSearch search,
        IReadOnlyCollection<string> excludedCategoryCodes,
        PatronOrder order,
        ListPage page,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastAdvancedSearch = search;
        LastExcludedCategoryCodes = excludedCategoryCodes;
        LastOrder = order;
        LastPage = page;
        return Task.FromResult(result);
    }
}
