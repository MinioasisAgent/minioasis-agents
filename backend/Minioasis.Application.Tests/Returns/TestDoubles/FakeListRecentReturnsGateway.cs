using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Returns.Results;

namespace Minioasis.Application.Tests.Returns.TestDoubles;

internal sealed class FakeListRecentReturnsGateway(ListRecentReturnsGatewayResult result) : IListRecentReturnsGateway
{
    public Task<ListRecentReturnsGatewayResult> ListRecentReturnsAsync(CancellationToken cancellationToken) =>
        Task.FromResult(result);
}
