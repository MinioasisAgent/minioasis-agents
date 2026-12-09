using Minioasis.Application.Items.Models;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Models;
using System.Globalization;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// The rules that the use cases of the title capability share (brief 013, part 3).
/// </summary>
internal static class TitleRules
{
    /// <summary>The number of titles in the list of the titles added last (part 2, step 3).</summary>
    public const int RecentTitleCount = 10;

    public static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    /// <summary>
    /// Orders a list by name, compared without regard to letter case, then by code. An entry without a description
    /// has its code as its name.
    /// </summary>
    public static IReadOnlyList<TResponse> Ordered<TResponse>(
        IEnumerable<CatalogueValue> values,
        Func<string, string, TResponse> create)
    {
        var named = values.Select(value => (value.Code, Name: ListRules.NameOrCode(value.Description, value.Code)));
        return [.. ListRules.Ordered(named, value => value.Name, value => value.Code)
            .Select(value => create(value.Code, value.Name))];
    }

    /// <summary>The value for the placeholder <c>{id}</c> of <c>titles.not_found</c>.</summary>
    public static Dictionary<string, string> IdentifierMetadata(TitleId titleId) =>
        new()
        {
            ["id"] = titleId.Value.ToString(CultureInfo.InvariantCulture)
        };

    /// <summary>The value for the placeholder <c>{copyId}</c> of <c>titles.copy_not_found</c> (brief 014, part 3).</summary>
    public static Dictionary<string, string> CopyIdentifierMetadata(ItemId copyId) =>
        new()
        {
            ["copyId"] = copyId.ToString()
        };
}
