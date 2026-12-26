using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The reservation that one check places on the test Koha, with the handwritten calls <c>addHold</c>, <c>listHolds</c>,
/// and <c>deleteHold</c> from the official contract (TS-013). Koha refuses to delete an item that is set aside, so the
/// clean-up deletes the reservation first. The application never makes these calls.
/// </summary>
internal sealed class TestKohaHolds(HttpClient client) : IAsyncDisposable
{
    private int? holdId;

    /// <summary>Places a reservation of the title for the patron, to be picked up at the service account's library.</summary>
    public async Task PlaceAsync(int patronId, int biblioId)
    {
        using var response = await client.PostAsJsonAsync(
            "holds",
            new
            {
                patron_id = patronId,
                biblio_id = biblioId,
                pickup_library_id = TestKohaHost.LibraryId
            },
            CancellationToken.None);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        holdId = (await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None)).GetProperty("hold_id").GetInt32();
    }

    /// <summary>The reservation's <c>status</c> as Koha holds it: <c>W</c> once the book is set aside.</summary>
    public async Task<string?> StatusAsync() => (await ReadAsync()).GetProperty("status").GetString();

    /// <summary>
    /// The reservation as Koha's <c>listHolds</c> returns it. Without <c>_match=exact</c>, Koha would also return every
    /// hold whose number contains this one.
    /// </summary>
    public async Task<JsonElement> ReadAsync()
    {
        using var response = await client.GetAsync($"holds?hold_id={holdId}&_match=exact", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var holds = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        return Assert.Single(holds.EnumerateArray());
    }

    public async ValueTask DisposeAsync()
    {
        if (holdId is { } id)
        {
            using var response = await client.DeleteAsync($"holds/{id}", CancellationToken.None);
        }
    }
}
