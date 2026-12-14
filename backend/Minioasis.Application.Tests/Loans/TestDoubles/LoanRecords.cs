using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using System.Globalization;

namespace Minioasis.Application.Tests.Loans.TestDoubles;

/// <summary>Loans and patrons as the gateways return them.</summary>
internal static class LoanRecords
{
    /// <summary>
    /// A loan of the item, whose title has the number <paramref name="itemId"/> + 1000 and whose loan has the number
    /// <paramref name="itemId"/> + 5000.
    /// </summary>
    public static CurrentLoan Loan(
        int itemId,
        string checkedOutAt,
        string dueAt,
        string? barcode = "MO-0001",
        string? title = "The Little Prince",
        int renewals = 0,
        decimal? price = null) =>
        new(
            LoanId.TryCreate(itemId + 5000, out var loanId) ? loanId : throw new ArgumentOutOfRangeException(nameof(itemId)),
            Item(itemId),
            itemId + 1000,
            barcode,
            title,
            DateTimeOffset.Parse(checkedOutAt, CultureInfo.InvariantCulture),
            DateTimeOffset.Parse(dueAt, CultureInfo.InvariantCulture),
            renewals,
            price);

    public static ItemId Item(int value) =>
        ItemId.TryCreate(value, out var itemId) ? itemId : throw new ArgumentOutOfRangeException(nameof(value));

    /// <summary>Patron 42 of the patron type <paramref name="patronTypeId"/>.</summary>
    public static GetPatronResponse Patron(bool expired = false, string? patronTypeId = "M3") =>
        new(
            "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", patronTypeId, PatronGender.Female,
            "900101011234", "012", null, null, null, null, null, null, null, null, Expired: expired);
}
