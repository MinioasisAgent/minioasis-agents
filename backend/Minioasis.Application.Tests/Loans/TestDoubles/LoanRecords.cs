using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Models;
using System.Globalization;

namespace Minioasis.Application.Tests.Loans.TestDoubles;

/// <summary>Loans as the gateway returns them.</summary>
internal static class LoanRecords
{
    /// <summary>A loan of the item, whose title has the number <paramref name="itemId"/> + 1000.</summary>
    public static CurrentLoan Loan(
        int itemId,
        string checkedOutAt,
        string dueAt,
        string? barcode = "MO-0001",
        string? title = "The Little Prince") =>
        new(
            Item(itemId),
            itemId + 1000,
            barcode,
            title,
            DateTimeOffset.Parse(checkedOutAt, CultureInfo.InvariantCulture),
            DateTimeOffset.Parse(dueAt, CultureInfo.InvariantCulture));

    public static ItemId Item(int value) =>
        ItemId.TryCreate(value, out var itemId) ? itemId : throw new ArgumentOutOfRangeException(nameof(value));
}
