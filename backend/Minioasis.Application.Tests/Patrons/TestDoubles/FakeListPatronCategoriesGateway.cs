using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Tests.Patrons.TestDoubles;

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
