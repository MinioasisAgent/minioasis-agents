using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Counts the titles that a title search matches (<c>countTitles</c>, brief 010, part 3, rule 6): the same text or
/// advanced search as <see cref="SearchTitlesUseCase"/>, checked in the same way, without a page.
/// </summary>
/// <remarks>
/// The library system gives no total for its list of titles, so the use case asks it whether a title exists at a
/// position, at most <see cref="ParallelReads"/> positions at the same time, and narrows the bounds of the total round
/// by round. A list field that matches no entry gives 0 without a title read. When a read fails, nothing is returned
/// in part.
/// </remarks>
public sealed class CountTitlesUseCase(
    ISearchCatalogueListGateway listGateway,
    ICountTitlesGateway countGateway) : IUseCase<CountTitlesRequest, TitleCountResponse>
{
    /// <summary>The most reads that the use case sends at the same time (rule 6).</summary>
    private const int ParallelReads = 8;

    /// <summary>The positions of the first round, the powers of 8 from 8 to 16,777,216 (rule 6.1).</summary>
    private static readonly int[] FirstPositions = [8, 64, 512, 4_096, 32_768, 262_144, 2_097_152, 16_777_216];

    public async Task<ApplicationResult<TitleCountResponse>> ExecuteAsync(
        CountTitlesRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Text is null)
        {
            return Failure(RequestErrorDefinitions.InvalidRequest);
        }

        if (TitleSearchRules.Check(request.Text, request.Advanced, out var search, out var advanced) is { } error)
        {
            return Failure(error);
        }

        if (advanced is { ListTexts.Count: > 0 })
        {
            advanced = await TitleSearchRules.WithListEntriesAsync(listGateway, advanced, cancellationToken);
            if (advanced is null)
            {
                return ApplicationResult<TitleCountResponse>.Success(new TitleCountResponse(0));
            }
        }

        Task<bool> HasTitleAtAsync(int position) =>
            advanced is { IsEmpty: false }
                ? countGateway.HasTitleAtAsync(advanced, position, cancellationToken)
                : countGateway.HasTitleAtAsync(search!, position, cancellationToken);

        return ApplicationResult<TitleCountResponse>.Success(new TitleCountResponse(await CountAsync(HasTitleAtAsync)));
    }

    /// <summary>
    /// Finds the number of titles by rounds of reads (rule 6). After each round, <c>lower</c> is the largest position
    /// known to hold a title, or 0, and <c>upper</c> the smallest known to hold none. A round's answers are read in
    /// that order, so that a title added or removed during the count cannot make the bounds cross.
    /// </summary>
    private static async Task<int> CountAsync(Func<int, Task<bool>> hasTitleAt)
    {
        var lower = 0;
        int? upper = null;
        IReadOnlyList<int> positions = FirstPositions;
        while (true)
        {
            var held = await Task.WhenAll(positions.Select(hasTitleAt));
            for (var index = 0; index < positions.Count; index++)
            {
                if (!held[index] && (upper is null || positions[index] < upper))
                {
                    upper = positions[index];
                }
            }

            for (var index = 0; index < positions.Count; index++)
            {
                if (held[index] && positions[index] > lower && (upper is null || positions[index] < upper))
                {
                    lower = positions[index];
                }
            }

            if (upper is not { } bound)
            {
                // Rule 6.1: every position of the first round holds a title.
                return FirstPositions[^1];
            }

            if (bound - lower == 1)
            {
                return lower;
            }

            positions = Between(lower, bound);
        }
    }

    /// <summary>
    /// Up to <see cref="ParallelReads"/> positions, in ascending order, that split the space between
    /// <paramref name="lower"/> and <paramref name="upper"/> into equal parts (rule 6.2). <paramref name="upper"/> is at
    /// least 2 more than <paramref name="lower"/>, so each position lies strictly between them.
    /// </summary>
    private static int[] Between(int lower, int upper)
    {
        var gap = upper - lower;
        var count = Math.Min(ParallelReads, gap - 1);
        return [.. Enumerable.Range(1, count).Select(part => lower + (int)((long)gap * part / (count + 1)))];
    }

    private static ApplicationResult<TitleCountResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<TitleCountResponse>.Failure(new ApplicationError(definition, TitleRules.NoMetadata));
}
