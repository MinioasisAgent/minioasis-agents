using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Responses;
using System.Diagnostics.CodeAnalysis;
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
    /// Reads, in one read, the entries whose numbers are among <paramref name="values"/> (brief 032, part 3). A value
    /// that is not an entry's number, such as a name saved before brief 032, is left out, and no read is made when no
    /// value is a number. Returns the entries by number, or the error of brief 001 when the read failed.
    /// </summary>
    public static async Task<(IReadOnlyDictionary<int, CatalogueEntryOfList>? Entries, ApplicationErrorDefinition? Error)> ReadCatalogueEntriesAsync(
        IReadCatalogueEntriesGateway gateway,
        IEnumerable<string?> values,
        CancellationToken cancellationToken)
    {
        List<CatalogueEntryId> entryIds =
        [
            .. values
                .Select(value => CatalogueEntryId.TryCreate(value, out var entryId) ? entryId : null)
                .OfType<CatalogueEntryId>()
                .DistinctBy(entryId => entryId.Value),
        ];
        var entries = new Dictionary<int, CatalogueEntryOfList>();
        if (entryIds.Count == 0)
        {
            return (entries, null);
        }

        var read = await gateway.ReadCatalogueEntriesAsync(entryIds, cancellationToken);
        if (!read.IsListed)
        {
            return (null, ListRules.ErrorOf(read.Outcome));
        }

        foreach (var entry in read.Entries)
        {
            entries.TryAdd(entry.Id, entry);
        }

        return (entries, null);
    }

    /// <summary>
    /// Whether <paramref name="value"/> is the number of an entry of <paramref name="list"/> among
    /// <paramref name="entries"/>, written in decimal without a sign or a leading zero (brief 032, part 3). The number of
    /// an entry of another list is not (brief 032, rule 3).
    /// </summary>
    public static bool IsEntryOf(
        IReadOnlyDictionary<int, CatalogueEntryOfList> entries,
        CatalogueList list,
        string value,
        [NotNullWhen(true)] out CatalogueEntryOfList? entry)
    {
        entry = CatalogueEntryId.TryCreate(value, out var entryId)
            && entries.TryGetValue(entryId.Value, out var found)
            && found.List == list
                ? found
                : null;
        return entry is not null;
    }

    /// <summary>
    /// The value that a record holds in the place of <paramref name="list"/>, as brief 032, rule 5, shows it: with the
    /// entry's name when it is the number of an entry of that list, and otherwise as itself, not in the list.
    /// </summary>
    public static ListValueResponse ListValueOf(
        IReadOnlyDictionary<int, CatalogueEntryOfList> entries,
        CatalogueList list,
        string value) =>
        IsEntryOf(entries, list, value, out var entry)
            ? new ListValueResponse(value, entry.Name, InList: true)
            : new ListValueResponse(value, value, InList: false);

    /// <summary>
    /// Checks the publisher, the series, and each tag of <paramref name="title"/> against their own lists, in that
    /// order, with one read (brief 032, rule 3). For an edit, <paramref name="current"/> is the record's fields, and a
    /// value that the record holds now in the same place is accepted without the read. Returns the error of the first
    /// value that is refused, the error of brief 001 when the read failed, or <c>null</c>.
    /// </summary>
    public static async Task<ApplicationErrorDefinition?> CheckListEntriesAsync(
        IReadCatalogueEntriesGateway gateway,
        NewTitle title,
        StoredTitle? current,
        CancellationToken cancellationToken)
    {
        var publisher = title.PublisherId is { } publisherId && !IsHeld(publisherId, current?.Publisher) ? publisherId : null;
        var series = title.SeriesId is { } seriesId && !IsHeld(seriesId, current?.Series) ? seriesId : null;
        string[] tags =
        [
            .. title.TagIds.Where(tag => current is null || !current.Tags.Any(held => IsHeld(tag, held))),
        ];
        var (entries, error) = await ReadCatalogueEntriesAsync(gateway, [publisher, series, .. tags], cancellationToken);
        if (entries is null)
        {
            return error;
        }

        if (publisher is not null && !IsEntryOf(entries, CatalogueList.Publishers, publisher, out _))
        {
            return TitleErrorDefinitions.InvalidPublisher;
        }

        if (series is not null && !IsEntryOf(entries, CatalogueList.Series, series, out _))
        {
            return TitleErrorDefinitions.InvalidSeries;
        }

        return tags.All(tag => IsEntryOf(entries, CatalogueList.Tags, tag, out _)) ? null : TitleErrorDefinitions.InvalidTag;
    }

    /// <summary>
    /// Whether <paramref name="value"/> is the value that the record holds now, which an edit accepts even when it is
    /// not an entry of its list (brief 032, rule 3). The held value is trimmed, as the value is, and the two must be
    /// equal exactly.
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
