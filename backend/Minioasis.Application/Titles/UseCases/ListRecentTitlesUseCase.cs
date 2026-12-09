using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Lists the 10 titles that the library system added last, newest first (<c>listRecentTitles</c>). A newer title has
/// a higher number.
/// </summary>
internal sealed class ListRecentTitlesUseCase(IListRecentTitlesGateway gateway) : IListRecentTitlesUseCase
{
    public async Task<ApplicationResult<IReadOnlyList<RecentTitleResponse>>> ExecuteAsync(CancellationToken cancellationToken)
    {
        var result = await gateway.ListRecentTitlesAsync(TitleRules.RecentTitleCount, cancellationToken);
        if (!result.IsListed)
        {
            return ApplicationResult<IReadOnlyList<RecentTitleResponse>>.Failure(new ApplicationError(
                ListRules.ErrorOf(result.Outcome),
                TitleOperationNames.ListRecent,
                TitleRules.NoMetadata));
        }

        return ApplicationResult<IReadOnlyList<RecentTitleResponse>>.Success(
        [
            .. result.Entries
                .OrderByDescending(title => title.Id.Value)
                .Take(TitleRules.RecentTitleCount)
                .Select(title => new RecentTitleResponse(title.Id.ToString(), title.Title, title.Author, title.Isbn)),
        ]);
    }
}
