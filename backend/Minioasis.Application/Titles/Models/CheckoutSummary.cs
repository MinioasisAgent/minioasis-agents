namespace Minioasis.Application.Titles.Models;

/// <summary>
/// How often and how recently a copy, or the copies of a title together, were checked out (brief 027, rules 2 and 3).
/// </summary>
public sealed record CheckoutSummary
{
    /// <param name="count">The number of checkouts, 0 or more. A renewal is not a checkout.</param>
    /// <param name="lastDate">The date of the last checkout, or <c>null</c> when there was none.</param>
    public CheckoutSummary(int count, DateOnly? lastDate)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        Count = count;
        LastDate = lastDate;
    }

    public int Count
    {
        get;
    }

    public DateOnly? LastDate
    {
        get;
    }

    /// <summary>
    /// The summary of a title from the summaries of its copies (brief 027, rule 3): the sum of their counts, and the
    /// latest of their dates, or <c>null</c> when none has one.
    /// </summary>
    public static CheckoutSummary OfTitle(IEnumerable<CheckoutSummary> copies)
    {
        ArgumentNullException.ThrowIfNull(copies);

        var count = 0;
        DateOnly? lastDate = null;
        foreach (var copy in copies)
        {
            count = checked(count + copy.Count);
            if (copy.LastDate is { } date && (lastDate is null || date > lastDate))
            {
                lastDate = date;
            }
        }

        return new CheckoutSummary(count, lastDate);
    }
}
