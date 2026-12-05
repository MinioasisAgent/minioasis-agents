using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The patrons that one check creates on the test Koha, and the handwritten calls that read and remove them
/// (TS-013). The paths and fields come from the official contract: getPatron, listPatrons, getPatronAccount,
/// addPatronCredit, and deletePatron. Koha refuses to delete a patron who owes money, so the clean-up first pays
/// what is still owed. The application never makes the clean-up calls.
/// </summary>
internal sealed class TestKohaPatrons(HttpClient client) : IAsyncDisposable
{
    private readonly List<int> created = [];

    /// <summary>A value that no earlier run used: the time and a random part, as ASCII letters and digits.</summary>
    public static string Unique() =>
        DateTime.UtcNow.ToString("yyMMddHHmmss", CultureInfo.InvariantCulture)
        + Random.Shared.Next(0x100000).ToString("X5", CultureInfo.InvariantCulture);

    /// <summary>Records a patron that the check created, so that it is removed even when an assertion fails.</summary>
    public void Created(int patronId) => created.Add(patronId);

    /// <summary>Koha's record of the patron, with its extended attributes.</summary>
    public async Task<JsonElement> GetAsync(int patronId)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"patrons/{patronId}");
        request.Headers.Add("x-koha-embed", "extended_attributes");
        using var response = await client.SendAsync(request, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
    }

    /// <summary>The numbers of the patrons whose surname is exactly <paramref name="surname"/>.</summary>
    public async Task<IReadOnlyList<int>> FindBySurnameAsync(string surname)
    {
        using var response = await client.GetAsync(
            $"patrons?surname={Uri.EscapeDataString(surname)}&_match=exact&_per_page=-1",
            CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var patrons = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        return [.. patrons.EnumerateArray().Select(patron => patron.GetProperty("patron_id").GetInt32())];
    }

    /// <summary>The patron's balance in Koha: what the patron owes, less any credit.</summary>
    public async Task<decimal> BalanceAsync(int patronId)
    {
        using var response = await client.GetAsync($"patrons/{patronId}/account", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var account = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        return account.GetProperty("balance").GetDecimal();
    }

    /// <summary>
    /// Tries to remove every patron, also after one removal failed, and then reports every patron that is left.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        var failures = new List<string>();
        foreach (var patronId in created.Distinct())
        {
            try
            {
                var failure = await RemoveAsync(patronId);
                if (failure is not null)
                {
                    failures.Add(failure);
                }
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
            {
                failures.Add($"test patron {patronId}: {exception.GetType().Name}");
            }
        }

        Assert.True(failures.Count == 0, $"The clean-up could not delete: {string.Join("; ", failures)}.");
    }

    /// <summary>
    /// Pays what the patron still owes, then deletes the patron. A patron that is already gone is skipped. Returns
    /// the failure, or <c>null</c>.
    /// </summary>
    private async Task<string?> RemoveAsync(int patronId)
    {
        using (var account = await client.GetAsync($"patrons/{patronId}/account", CancellationToken.None))
        {
            if (account.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            var balance = (await account.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None))
                .GetProperty("balance")
                .GetDecimal();
            if (balance > 0)
            {
                using var payment = await client.PostAsJsonAsync(
                    $"patrons/{patronId}/account/credits",
                    new
                    {
                        amount = balance,
                        credit_type = "PAYMENT",
                        library_id = TestKohaHost.LibraryId
                    },
                    CancellationToken.None);
            }
        }

        using var deleted = await client.DeleteAsync($"patrons/{patronId}", CancellationToken.None);
        return deleted.StatusCode == HttpStatusCode.NoContent
            ? null
            : $"test patron {patronId}: Koha answered {(int)deleted.StatusCode}";
    }
}
