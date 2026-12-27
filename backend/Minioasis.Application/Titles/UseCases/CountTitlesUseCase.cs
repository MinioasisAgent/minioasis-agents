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
/// position, at most 2 positions at the same time, and narrows the bounds of the total round by round. A list field
/// that matches no entry gives 0 without a title read. When a read fails, nothing is returned in part.
/// </remarks>
public sealed class CountTitlesUseCase(
    ISearchCatalogueListGateway listGateway,
    ICountTitlesGateway countGateway) : IUseCase<CountTitlesRequest, TitleCountResponse>
{
    /// <summary>The largest total that the use case finds, 3^15 (rule 6.1).</summary>
    private const int LargestPosition = 14_348_907;

    /// <summary>The positions of the first rounds, the powers of 3 from 3 to 3^15, two in each round (rule 6.1).</summary>
    private static readonly int[][] FirstRounds =
    [
        [3, 9],
        [27, 81],
        [243, 729],
        [2_187, 6_561],
        [19_683, 59_049],
        [177_147, 531_441],
        [1_594_323, 4_782_969],
        [LargestPosition],
    ];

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
    /// Finds the number of titles by rounds of at most 2 reads (rule 6). <c>lower</c> is the largest position known to
    /// hold a title, or 0, and <c>upper</c> the smallest known to hold none, or <see cref="int.MaxValue"/> while no
    /// position is known to hold none.
    /// </summary>
    private static async Task<int> CountAsync(Func<int, Task<bool>> hasTitleAt)
    {
        var lower = 0;
        var upper = int.MaxValue;
        foreach (var positions in FirstRounds)
        {
            (lower, upper) = await NarrowAsync(hasTitleAt, positions, lower, upper);
            if (upper != int.MaxValue)
            {
                break;
            }
        }

        if (upper == int.MaxValue)
        {
            // Rule 6.1: the position 3^15 holds a title.
            return LargestPosition;
        }

        while (upper - lower > 1)
        {
            (lower, upper) = await NarrowAsync(hasTitleAt, Between(lower, upper), lower, upper);
        }

        return lower;
    }

    /// <summary>
    /// Reads the positions of one round at the same time, waits for every answer, and returns the narrowed bounds. The
    /// upper bound is settled first, and only a position below it can raise the lower bound, so that a title added or
    /// removed during the count cannot make the bounds cross.
    /// </summary>
    private static async Task<(int Lower, int Upper)> NarrowAsync(
        Func<int, Task<bool>> hasTitleAt,
        int[] positions,
        int lower,
        int upper)
    {
        var held = await Task.WhenAll(positions.Select(hasTitleAt));
        for (var index = 0; index < positions.Length; index++)
        {
            if (!held[index] && positions[index] < upper)
            {
                upper = positions[index];
            }
        }

        for (var index = 0; index < positions.Length; index++)
        {
            if (held[index] && positions[index] > lower && positions[index] < upper)
            {
                lower = positions[index];
            }
        }

        return (lower, upper);
    }

    /// <summary>
    /// The 2 positions, in ascending order, that split the space between <paramref name="lower"/> and
    /// <paramref name="upper"/> into three equal parts, or the one position between them when only one is left
    /// (rule 6.2). <paramref name="upper"/> is at least 2 more than <paramref name="lower"/>, so each position lies
    /// strictly between them.
    /// </summary>
    private static int[] Between(int lower, int upper)
    {
        var gap = upper - lower;
        return gap == 2 ? [lower + 1] : [lower + (gap / 3), lower + (gap * 2 / 3)];
    }

    private static ApplicationResult<TitleCountResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<TitleCountResponse>.Failure(new ApplicationError(definition, TitleRules.NoMetadata));
}
