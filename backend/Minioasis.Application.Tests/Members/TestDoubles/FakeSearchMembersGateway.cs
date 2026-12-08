using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Results;

namespace Minioasis.Application.Tests.Members.TestDoubles;

internal sealed class FakeSearchMembersGateway(SearchMembersGatewayResult result) : ISearchMembersGateway
{
    private int calls;

    public int Calls => calls;

    public MemberSearch? LastSearch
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

    public Task<SearchMembersGatewayResult> SearchMembersAsync(
        MemberSearch search,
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
