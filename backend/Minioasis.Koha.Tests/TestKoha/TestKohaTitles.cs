using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The titles that one check creates on the test Koha through the application, and the handwritten calls that read
/// their items and remove them (TS-013). The paths come from the official contract: getBiblioItems, deleteItem, and
/// deleteBiblio. The application never makes the clean-up calls.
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
