using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The vendors that one check creates on the test Koha, through the application or by hand, and the handwritten calls
/// that create, read, and remove them (TS-013). The paths come from <c>contracts/vendors.openapi.json</c>: addVendor,
/// getVendor, and deleteVendor. The application never makes the clean-up calls.
/// </summary>
internal sealed class TestKohaVendors(HttpClient client) : IAsyncDisposable
{
    private readonly List<int> created = [];

    /// <summary>A name that no earlier run used: a prefix, the time, and a random part.</summary>
    public static string UniqueName(string prefix) =>
        $"{prefix} {DateTime.UtcNow.ToString("yyMMddHHmmss", CultureInfo.InvariantCulture)}"
        + Random.Shared.Next(0x10000).ToString("X4", CultureInfo.InvariantCulture);

    /// <summary>Records a vendor that the check created, so that it is removed even when an assertion fails.</summary>
    public void Created(string vendorId) => created.Add(int.Parse(vendorId, CultureInfo.InvariantCulture));

    /// <summary>Creates a vendor with a name and a type without the application, and records it for the clean-up.</summary>
    public async Task<string> CreateAsync(string name, string type)
    {
        using var response = await client.PostAsJsonAsync("acquisitions/vendors", new
        {
            name,
            type
        }, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var vendorId = (await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None))
            .GetProperty("id").GetInt32().ToString(CultureInfo.InvariantCulture);
        Created(vendorId);
        return vendorId;
    }

    /// <summary>Whether Koha still holds the vendor, read without the application.</summary>
    public async Task<bool> ExistsAsync(string vendorId)
    {
        using var response = await client.GetAsync($"acquisitions/vendors/{vendorId}", CancellationToken.None);
        Assert.True(
            response.StatusCode is HttpStatusCode.OK or HttpStatusCode.NotFound,
            $"Koha answered {(int)response.StatusCode} to the read of vendor {vendorId}.");
        return response.StatusCode == HttpStatusCode.OK;
    }

    /// <summary>Deletes a vendor without the application, as a removal in Koha itself would.</summary>
    public async Task DeleteAsync(string vendorId)
    {
        using var response = await client.DeleteAsync($"acquisitions/vendors/{vendorId}", CancellationToken.None);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    /// <summary>
    /// Deletes every recorded vendor, also after one deletion failed, and then reports every vendor that is left. A
    /// vendor that the check removed itself answers 404, which is not a failure.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        var failures = new List<string>();
        foreach (var vendorId in created.Distinct())
        {
            try
            {
                using var deleted = await client.DeleteAsync($"acquisitions/vendors/{vendorId}", CancellationToken.None);
                if (deleted.StatusCode is not (HttpStatusCode.NoContent or HttpStatusCode.NotFound))
                {
                    failures.Add($"vendor {vendorId}: {(int)deleted.StatusCode}");
                }
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
            {
                failures.Add($"vendor {vendorId}: {exception.GetType().Name}");
            }
        }

        Assert.True(failures.Count == 0, $"The clean-up could not delete: {string.Join("; ", failures)}.");
    }
}
