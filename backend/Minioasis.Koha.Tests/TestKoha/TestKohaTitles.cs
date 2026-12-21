using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The titles that one check creates on the test Koha, through the application or by hand, and the handwritten calls
/// that create a record, read a record and its items, and remove them (TS-013). The paths come from the official
/// contract: addBiblio, getBiblio, addBiblioItem, getBiblioItems, deleteItem, and deleteBiblio. The application never
/// makes the clean-up calls.
/// </summary>
internal sealed class TestKohaTitles(HttpClient client) : IAsyncDisposable
{
    private readonly List<int> created = [];

    /// <summary>A barcode that no earlier run used: a prefix, the time, and a random part.</summary>
    public static string UniqueBarcode() =>
        "MOT" + DateTime.UtcNow.ToString("yyMMddHHmmss", CultureInfo.InvariantCulture)
        + Random.Shared.Next(0x10000).ToString("X4", CultureInfo.InvariantCulture);

    /// <summary>Records a title that the check created, so that it and its items are removed even when an assertion fails.</summary>
    public void Created(string titleId) => created.Add(int.Parse(titleId, CultureInfo.InvariantCulture));

    /// <summary>Forgets a title that the check deleted itself, so that the clean-up does not look for it.</summary>
    public void Deleted(string titleId) => created.Remove(int.Parse(titleId, CultureInfo.InvariantCulture));

    /// <summary>
    /// Creates a record with the leader of brief 013, rule 7, and <paramref name="fields"/>, a JSON array of
    /// MARC-in-JSON fields, without the application, and records it for the clean-up.
    /// </summary>
    public async Task<string> CreateRecordAsync(string fields)
    {
        using var content = new StringContent(
            $$"""{"leader":"00000nam a22000007a 4500","fields":{{fields}}}""",
            Encoding.UTF8);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/marc-in-json");
        using var request = new HttpRequestMessage(HttpMethod.Post, "biblios") { Content = content };
        request.Headers.Add("x-confirm-not-duplicate", "1");
        using var response = await client.SendAsync(request, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var titleId = (await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None))
            .GetProperty("id").GetInt32().ToString(CultureInfo.InvariantCulture);
        Created(titleId);
        return titleId;
    }

    /// <summary>Creates an item of the title without the application, with the given item type, and returns its number.</summary>
    public async Task<int> CreateItemAsync(string titleId, string itemTypeId)
    {
        using var response = await client.PostAsJsonAsync(
            $"biblios/{titleId}/items",
            new
            {
                external_id = UniqueBarcode(),
                home_library_id = TestKohaHost.LibraryId,
                holding_library_id = TestKohaHost.LibraryId,
                item_type_id = itemTypeId,
            },
            CancellationToken.None);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None)).GetProperty("item_id").GetInt32();
    }

    /// <summary>Koha's own record of the title, as MARC-in-JSON, read without the application.</summary>
    public async Task<JsonElement> RecordAsync(string titleId)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"biblios/{titleId}");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/marc-in-json"));
        using var response = await client.SendAsync(request, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
    }

    /// <summary>
    /// The <c>collection_title</c> that Koha's <c>getBiblio</c> gives the title, read without the application. Koha
    /// fills it with the title's tags only when <c>690 $a</c> is mapped to <c>biblioitems.collectiontitle</c> (brief 032,
    /// decision 4).
    /// </summary>
    public Task<string?> CollectionTitleAsync(string titleId) => ColumnAsync(titleId, "collection_title");

    /// <summary>
    /// The <c>collection_volume</c> that Koha's <c>getBiblio</c> gives the title, read without the application. Koha
    /// fills it with the title's language codes only when <c>041 $a</c> is mapped to
    /// <c>biblioitems.collectionvolume</c> (brief 050, decision 4).
    /// </summary>
    public Task<string?> CollectionVolumeAsync(string titleId) => ColumnAsync(titleId, "collection_volume");

    /// <summary>A text column of the title that Koha's <c>getBiblio</c> gives, or <c>null</c> when it is not a string.</summary>
    private async Task<string?> ColumnAsync(string titleId, string column)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"biblios/{titleId}");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await client.SendAsync(request, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var biblio = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        return biblio.TryGetProperty(column, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    /// <summary>Koha's own record of the title's items, read without the application.</summary>
    public async Task<IReadOnlyList<JsonElement>> ItemsAsync(string titleId)
    {
        using var response = await client.GetAsync($"biblios/{titleId}/items?_per_page=-1", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var items = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        return [.. items.EnumerateArray()];
    }

    /// <summary>
    /// Deletes every item of every recorded title, then the title, also after one deletion failed, and then reports
    /// every title that is left.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        var failures = new List<string>();
        foreach (var titleId in created.Distinct())
        {
            try
            {
                foreach (var item in await ItemsAsync(titleId.ToString(CultureInfo.InvariantCulture)))
                {
                    var itemId = item.GetProperty("item_id").GetInt32();
                    using var deletedItem = await client.DeleteAsync($"items/{itemId}", CancellationToken.None);
                    if (deletedItem.StatusCode != HttpStatusCode.NoContent)
                    {
                        failures.Add($"item {itemId}: {(int)deletedItem.StatusCode}");
                    }
                }

                using var deleted = await client.DeleteAsync($"biblios/{titleId}", CancellationToken.None);
                if (deleted.StatusCode != HttpStatusCode.NoContent)
                {
                    failures.Add($"title {titleId}: {(int)deleted.StatusCode}");
                }
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
            {
                failures.Add($"title {titleId}: {exception.GetType().Name}");
            }
        }

        Assert.True(failures.Count == 0, $"The clean-up could not delete: {string.Join("; ", failures)}.");
    }
}
