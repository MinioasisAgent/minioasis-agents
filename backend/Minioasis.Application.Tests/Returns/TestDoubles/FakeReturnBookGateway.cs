using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.Results;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Tests.Returns.TestDoubles;

/// <summary>
/// The return gateway, answering with what the test sets and recording each call in order.
/// </summary>
internal sealed class FakeReturnBookGateway(ReturnBookGatewayResult result) : IReturnBookGateway
{
    private readonly List<string> calls = [];

    /// <summary>The copy that <see cref="FindCopyAsync"/> finds, or <c>null</c> when no copy has the barcode.</summary>
    public CopyToReturn? Copy
    {
        get; set;
    }

    /// <summary>When set, <see cref="FindCopyAsync"/> throws it, as a failure of Koha.</summary>
    public Exception? FindFailure
    {
        get; set;
    }

    /// <summary>When set, <see cref="MarkCopyDamagedAsync"/> throws it, as a failure of Koha.</summary>
    public Exception? MarkFailure
    {
        get; set;
    }

    /// <summary>When set, <see cref="ReturnBookAsync"/> throws it, as a failure of Koha.</summary>
    public Exception? ReturnFailure
    {
        get; set;
    }

    /// <summary>The calls in order: <c>find</c>, <c>mark {title} {copy}</c>, and <c>return</c>.</summary>
    public IReadOnlyList<string> Log => calls;

    /// <summary>The number of calls to the gateway, which is 0 when Koha was not called.</summary>
    public int Calls => calls.Count;

    public Barcode? LastBarcode
    {
        get; private set;
    }

    public Task<ReturnBookGatewayResult> ReturnBookAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        calls.Add("return");
        LastBarcode = barcode;
        return ReturnFailure is null ? Task.FromResult(result) : Task.FromException<ReturnBookGatewayResult>(ReturnFailure);
    }

    public Task<CopyToReturn?> FindCopyAsync(Barcode barcode, CancellationToken cancellationToken)
    {
        calls.Add("find");
        LastBarcode = barcode;
        return FindFailure is null ? Task.FromResult(Copy) : Task.FromException<CopyToReturn?>(FindFailure);
    }

    public Task MarkCopyDamagedAsync(TitleId titleId, ItemId itemId, CancellationToken cancellationToken)
    {
        calls.Add($"mark {titleId} {itemId}");
        return MarkFailure is null ? Task.CompletedTask : Task.FromException(MarkFailure);
    }
}
