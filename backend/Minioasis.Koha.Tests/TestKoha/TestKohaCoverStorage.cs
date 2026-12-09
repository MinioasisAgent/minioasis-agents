using Minioasis.Application.Covers.Abstractions;
using Minioasis.Application.Covers.Models;
using Minioasis.Application.Covers.Outcomes;
using Minioasis.Application.Covers.Results;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// A cover storage that holds nothing, for the test Koha checks that remove a title: the title's cover is deleted from
/// Minioasis's own storage, which these checks do not test (brief 012).
/// </summary>
internal sealed class TestKohaCoverStorage : ICoverStorageGateway
{
    public Task<CoverWriteOutcome> StoreAsync(TitleId titleId, CoverImage image, CancellationToken cancellationToken) =>
        Task.FromResult(CoverWriteOutcome.Succeeded);

    public Task<ReadCoverGatewayResult> ReadAsync(TitleId titleId, CoverSize size, CancellationToken cancellationToken) =>
        Task.FromResult(ReadCoverGatewayResult.Failed(CoverReadOutcome.NotFound));

    public Task<CoverWriteOutcome> DeleteAsync(TitleId titleId, CoverSize size, CancellationToken cancellationToken) =>
        Task.FromResult(CoverWriteOutcome.Succeeded);
}
