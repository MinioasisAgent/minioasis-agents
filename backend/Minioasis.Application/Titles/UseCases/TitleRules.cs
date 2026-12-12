using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.UseCases;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Models;
using System.Globalization;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// The rules that the use cases of the title capability share (brief 013, part 3).
/// </summary>
internal static class TitleRules
{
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

    /// <summary>
    /// Checks a publisher or a source against its catalogue list (brief 026, rule 5): the value must equal the name of
    /// an entry of <paramref name="list"/> without regard to letter case, and the entry's name, as the library system
    /// spells it, is the one to write. A value that is in no entry is refused with <paramref name="notListed"/>, and a
    /// failed read with the error of brief 001.
    /// </summary>
    public static async Task<ListedName> ListedNameAsync(
        IFindCatalogueEntryGateway finder,
        CatalogueList list,
        string value,
        ApplicationErrorDefinition notListed,
        CancellationToken cancellationToken)
    {
        var found = await finder.FindCatalogueEntriesAsync(list, value, cancellationToken);
        if (!found.IsListed)
        {
            return ListedName.Refused(ListRules.ErrorOf(found.Outcome));
        }

        return CatalogueListRules.Named(found.Entries, value) is { } entry
            ? ListedName.Listed(entry.Name)
            : ListedName.Refused(notListed);
    }

    /// <summary>
    /// Whether <paramref name="value"/> is the value that the record holds now, which an edit accepts even when it is
    /// not in its list (brief 026, rule 5). The held value is trimmed, as the value is, and the two must be equal
    /// exactly. A value that differs only in letter case is not the held value: it is checked against the list, so
    /// that the list's spelling is written.
    /// </summary>
    public static bool IsHeld(string value, string? held) =>
        string.Equals(value, held?.Trim(), StringComparison.Ordinal);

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
