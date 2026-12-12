using Minioasis.Application.Loans.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.Results;
using Minioasis.Application.Shared.Models;
using System.Globalization;

namespace Minioasis.Api.Tests.Returns.TestDoubles;

/// <summary>
/// The two gateways of the return capability, answering with what the test sets and recording each call.
/// </summary>
internal sealed class FakeReturnGateways : IReturnBookGateway, IListRecentReturnsGateway
{
    private int calls;

    public ReturnBookGatewayResult Return
    {
        get; set;
    } = ReturnBookGatewayResult.Returned(Book(reservation: null));

    public ListRecentReturnsGatewayResult Recent { get; set; } = ListRecentReturnsGatewayResult.Listed(0, []);

    /// <summary>The number of calls to either gateway, which is 0 when Koha was not called.</summary>
    public int Calls => calls;

    public Barcode? LastBarcode
    {
        get; private set;
    }

    public ListPage? LastPage
    {
        get; private set;
    }

    public static ReturnPatron Patron(int id, string? cardNumber, string? firstName, string? lastName) =>
        new(PatronId.TryCreate(id, out var patronId) ? patronId : throw new ArgumentOutOfRangeException(nameof(id)), cardNumber, firstName, lastName);

    public static DateTimeOffset At(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture);

    public static ReturnedBook Book(FoundReservation? reservation) =>
        new(
            12,
            "30001",
            "The Little Prince",
            At("2026-12-08T10:15:00+08:00"),
            At("2026-12-20T23:59:00+08:00"),
            Patron(42, "1043", "Mei Ling", "Tan"),
            reservation);

    public Task<ReturnBookGatewayResult> ReturnBookAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastBarcode = barcode;
        return Task.FromResult(Return);
    }

    public Task<ListRecentReturnsGatewayResult> ListRecentReturnsAsync(ListPage page, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPage = page;
        return Task.FromResult(Recent);
    }
}
