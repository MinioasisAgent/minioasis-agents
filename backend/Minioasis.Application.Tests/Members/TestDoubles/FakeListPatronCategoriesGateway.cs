using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Results;

namespace Minioasis.Application.Tests.Members.TestDoubles;

internal sealed class FakeListPatronCategoriesGateway(ListGatewayResult<PatronCategory> result) : IListPatronCategoriesGateway
{
    private int calls;

    public FakeListPatronCategoriesGateway(params PatronCategory[] categories)
        : this(ListGatewayResult<PatronCategory>.Listed(categories))
    {
    }

    public int Calls => calls;

    public Task<ListGatewayResult<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult(result);
    }
}
