using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Requests;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// The steps that listing titles and counting them share (brief 010, part 3): the check of the text and the advanced
/// search, and the search of the lists of the advanced search's list fields (brief 032, part 3).
/// </summary>
internal static class TitleSearchRules
{
    /// <summary>The most entries of a list that one field uses (brief 032, decision 7).</summary>
    private const int MaximumListEntries = 100;

    /// <summary>
    /// Checks the text and the advanced search, and returns the error of the first problem, or <c>null</c> with both.
    /// An advanced search with a text that is not empty is an invalid request; then the advanced search is checked as
    /// <see cref="TitleAdvancedSearch.TryCreate"/> says; then a text of more than 100 characters is an invalid search
    /// (brief 010, rule 1; brief 025, part 3).
    /// </summary>
    public static ApplicationErrorDefinition? Check(
        string text,
        TitleAdvancedSearchRequest? advancedRequest,
        out TitleSearch? search,
        out TitleAdvancedSearch? advanced)
    {
        search = null;
        advanced = null;
        if (advancedRequest is not null)
        {
            if (text.Trim().Length > 0)
            {
                return RequestErrorDefinitions.InvalidRequest;
            }

            if (TitleAdvancedSearch.TryCreate(advancedRequest, out advanced) is { } error)
            {
                return error;
            }
        }

        return TitleSearch.TryCreate(text, out search) ? null : TitleErrorDefinitions.InvalidSearch;
    }

    /// <summary>
    /// Searches the list of each filled list field for the first <see cref="MaximumListEntries"/> entries, in name
    /// order, whose name contains every word (brief 032, part 3), one field after the other. Returns the search with the
    /// numbers of each field's entries, or <c>null</c> as soon as a field matches no entry.
    /// </summary>
    public static async Task<TitleAdvancedSearch?> WithListEntriesAsync(
        ISearchCatalogueListGateway listGateway,
        TitleAdvancedSearch advanced,
        CancellationToken cancellationToken)
    {
        if (!ListPage.TryCreate(1, MaximumListEntries, out var firstEntries))
        {
            throw new InvalidOperationException("The page of list entries is not a valid page.");
        }

        var conditions = new List<TitleListCondition>();
        foreach (var text in advanced.ListTexts)
        {
            if (!CatalogueSearch.TryCreate(string.Join(' ', text.Words), out var search))
            {
                throw new InvalidOperationException("A filled list field is not a valid search of its list.");
            }

            var list = text.Field switch
            {
                TitleListField.Publisher => CatalogueList.Publishers,
                TitleListField.Series => CatalogueList.Series,
                TitleListField.Tag => CatalogueList.Tags,
                TitleListField.CopySource => CatalogueList.Sources,
                _ => throw new ArgumentOutOfRangeException(nameof(advanced), text.Field, "A list field without a list."),
            };
            var found = await listGateway.SearchCatalogueListAsync(list, search, firstEntries, cancellationToken);
            if (found.Entries.Count == 0)
            {
                return null;
            }

            conditions.Add(new TitleListCondition(text.Field, [.. found.Entries.Select(entry => entry.Id)]));
        }

        return advanced.WithListEntries(conditions);
    }
}
