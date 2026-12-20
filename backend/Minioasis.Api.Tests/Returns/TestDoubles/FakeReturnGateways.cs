using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Titles.Models;
using System.Collections.Concurrent;
using System.Globalization;

namespace Minioasis.Api.Tests.Returns.TestDoubles;

/// <summary>
/// The two gateways of the return capability, answering with what the test sets and recording each call.
/// </summary>
internal sealed class FakeReturnGateways : IReturnBookGateway, IListRecentReturnsGateway
{
    private readonly ConcurrentQueue<string> log = new();

    public ReturnBookGatewayResult Return
    {
        get; set;
    } = ReturnBookGatewayResult.Returned(Book(reservation: null));

    public ListedPage<ReturnedLoan> Recent { get; set; } = new ListedPage<ReturnedLoan>(0, []);

    /// <summary>The copy that the find returns; <c>null</c> is a barcode that no copy has.</summary>
    public CopyToReturn? Copy
    {
        get; set;
    } = new(
        TitleId.TryCreate(12, out var titleId) ? titleId : throw new InvalidOperationException(),
        ItemId.TryCreate(17, out var itemId) ? itemId : throw new InvalidOperationException(),
        OnLoan: true,
        Damaged: false);

    /// <summary>The number of calls to either gateway, which is 0 when Koha was not called.</summary>
    public int Calls => log.Count;

    /// <summary>Every call in order: <c>find</c>, <c>mark {title} {copy}</c>, <c>return</c>, or <c>list</c>.</summary>
    public IReadOnlyList<string> Log => [.. log];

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

    public static ReturnedBook Book(
        FoundReservation? reservation,
        string returnedAt = "2026-12-08T10:15:00+08:00",
        bool damaged = false) =>
        new(
            12,
            "30001",
            "The Little Prince",
            At(returnedAt),
            At("2026-12-20T23:59:00+08:00"),
            Patron(42, "1043", "Mei Ling", "Tan"),
            reservation,
            damaged);

    public Task<ReturnBookGatewayResult> ReturnBookAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        log.Enqueue("return");
        LastBarcode = barcode;
        return Task.FromResult(Return);
    }

    public Task<CopyToReturn?> FindCopyAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        log.Enqueue("find");
        LastBarcode = barcode;
        return Task.FromResult(Copy);
    }

    public Task MarkCopyDamagedAsync(TitleId titleId, ItemId itemId, CancellationToken cancellationToken)
    {
        log.Enqueue($"mark {titleId} {itemId}");
        return Task.CompletedTask;
    }

    public Task<ListedPage<ReturnedLoan>> ListRecentReturnsAsync(ListPage page, CancellationToken cancellationToken)
    {
        log.Enqueue("list");
        LastPage = page;
        return Task.FromResult(Recent);
    }
}
