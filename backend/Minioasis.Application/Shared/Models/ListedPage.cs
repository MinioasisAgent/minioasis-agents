namespace Minioasis.Application.Shared.Models;

/// <summary>
/// One page of a list that the library system reads one page at a time, in the library system's order, and the number
/// of all entries of the list, which can be more than the entries of the page.
/// </summary>
public sealed record ListedPage<TEntry>
{
    public ListedPage(int total, IReadOnlyList<TEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentOutOfRangeException.ThrowIfLessThan(total, entries.Count);
        Total = total;
        Entries = entries;
    }

    public int Total
    {
        get;
    }

    public IReadOnlyList<TEntry> Entries
    {
        get;
    }
}
