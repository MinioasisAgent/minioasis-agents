using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Tests.Patrons.TestDoubles;

internal sealed class FakeListPatronCategoriesGateway(params PatronCategory[] categories) : IListPatronCategoriesGateway
{
    private int calls;

    public int Calls => calls;

    public Task<IReadOnlyList<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult<IReadOnlyList<PatronCategory>>(categories);
    }
}
