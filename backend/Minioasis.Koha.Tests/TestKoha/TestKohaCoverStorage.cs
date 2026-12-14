using Minioasis.Application.Shared.Files;
using Minioasis.Application.Shared.Images;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// A cover storage that holds nothing, for the test Koha checks that remove a title: the title's cover is deleted from
/// Minioasis's own storage, which these checks do not test (brief 012).
/// </summary>
internal sealed class TestKohaCoverStorage : IImageStorageGateway<TitleId>
{
    public Task<FileWriteOutcome> StoreAsync(TitleId ownerId, ImageSize size, ReadOnlyMemory<byte> content, CancellationToken cancellationToken) =>
        Task.FromResult(FileWriteOutcome.Succeeded);

    public Task<ReadFileGatewayResult> ReadAsync(TitleId ownerId, ImageSize size, CancellationToken cancellationToken) =>
        Task.FromResult(ReadFileGatewayResult.Failed(FileReadOutcome.NotFound));

    public Task<FileWriteOutcome> DeleteAsync(TitleId ownerId, ImageSize size, CancellationToken cancellationToken) =>
        Task.FromResult(FileWriteOutcome.Succeeded);
}
