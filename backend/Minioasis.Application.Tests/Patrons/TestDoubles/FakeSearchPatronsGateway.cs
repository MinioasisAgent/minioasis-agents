using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Results;

namespace Minioasis.Application.Tests.Patrons.TestDoubles;

internal sealed class FakeSearchPatronsGateway(SearchPatronsGatewayResult result) : ISearchPatronsGateway
{
    private int calls;

    public int Calls => calls;

    public PatronSearch? LastSearch
    {
        get; private set;
    }

    public IReadOnlyCollection<string>? LastExcludedCategoryCodes
    {
        get; private set;
    }

    public int? LastLimit
    {
        get; private set;
    }

    public Task<SearchPatronsGatewayResult> SearchPatronsAsync(
        PatronSearch search,
        IReadOnlyCollection<string> excludedCategoryCodes,
        int limit,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastSearch = search;
        LastExcludedCategoryCodes = excludedCategoryCodes;
        LastLimit = limit;
        return Task.FromResult(result);
    }
}
