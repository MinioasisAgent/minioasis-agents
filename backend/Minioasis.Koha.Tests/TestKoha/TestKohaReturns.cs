using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// Returns the items that one check checked out on the test Koha, with <c>addCheckin</c> from the official contract, so that
/// the clean-up can delete the items and the patrons (TS-013). Koha refuses to delete an item on loan, and a patron
/// with a loan. The application never makes this call.
/// </summary>
internal sealed class TestKohaReturns(HttpClient client) : IAsyncDisposable
{
    private readonly List<int> checkedOut = [];

    /// <summary>Records an item that the check may have checked out, so that it is returned even when an assertion fails.</summary>
    public void CheckedOut(int itemId) => checkedOut.Add(itemId);

    /// <summary>Returns the item now and fails the check unless Koha answers 200.</summary>
    public async Task ReturnAsync(int itemId)
    {
        using var response = await CheckInAsync(itemId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>
    /// Returns every recorded item. An item that is not on loan is answered with an error, which is ignored: the
    /// deletion of the item reports anything that is left.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        foreach (var itemId in checkedOut.Distinct())
        {
            try
            {
                using var response = await CheckInAsync(itemId);
            }
            catch (HttpRequestException)
            {
                // The deletion of the item reports it.
            }
        }
    }

    private Task<HttpResponseMessage> CheckInAsync(int itemId) =>
        client.PostAsJsonAsync("checkins", new
        {
            item_id = itemId,
            library_id = TestKohaHost.LibraryId
        }, CancellationToken.None);
}
