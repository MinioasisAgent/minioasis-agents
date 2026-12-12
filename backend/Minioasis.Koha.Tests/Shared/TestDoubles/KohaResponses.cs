using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Minioasis.Koha.Tests.Shared.TestDoubles;

/// <summary>
/// Koha's answers, shaped as the test Koha (26.05) sends them.
/// </summary>
internal static class KohaResponses
{
    /// <summary>The content type that the test Koha sends with a 401 and a 403.</summary>
    public const string Utf8WithoutHyphen = "application/json; charset=utf8";

    public static HttpResponseMessage Json(HttpStatusCode status, string json, string contentType = "application/json")
    {
        var content = new ByteArrayContent(Encoding.UTF8.GetBytes(json));
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        return new HttpResponseMessage(status) { Content = content };
    }

    public static HttpResponseMessage Token(string token = "token-1", int expiresIn = 3600, string tokenType = "Bearer") =>
        Json(
            HttpStatusCode.OK,
            JsonSerializer.Serialize(new
            {
                access_token = token,
                token_type = tokenType,
                expires_in = expiresIn
            }));

    public static HttpResponseMessage Item(int itemId, int biblioId, string? barcode, string? callNumber) =>
        Json(HttpStatusCode.OK, ItemJson(itemId, biblioId, barcode, callNumber));

    public static string ItemJson(int itemId, int biblioId, string? barcode, string? callNumber, string? acquisitionSource = null) =>
        JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["item_id"] = itemId,
            ["biblio_id"] = biblioId,
            ["external_id"] = barcode,
            ["callnumber"] = callNumber,
            ["acquisition_source"] = acquisitionSource,
            ["acquisition_date"] = "2026-11-23",
            ["damaged_status"] = 0,
            ["home_library_id"] = "TEST",
            ["timestamp"] = "2026-11-23T08:00:00+00:00",
        });

    public static HttpResponseMessage ItemNotFound() =>
        Json(HttpStatusCode.NotFound, """{"error":"Item not found","error_code":"not_found"}""");

    public static HttpResponseMessage Status(HttpStatusCode status) => new(status);

    /// <summary>
    /// A JSON answer whose text holds <paramref name="marker"/> where the raw bytes <c>ED A0 80</c> stand: the UTF-8
    /// encoding of a lone surrogate, which is not valid UTF-8.
    /// </summary>
    public static HttpResponseMessage JsonWithInvalidUtf8(HttpStatusCode status, string json, string marker)
    {
        var parts = json.Split(marker);
        var bytes = new List<byte>();
        for (var index = 0; index < parts.Length; index++)
        {
            if (index > 0)
            {
                bytes.AddRange([0xED, 0xA0, 0x80]);
            }

            bytes.AddRange(Encoding.UTF8.GetBytes(parts[index]));
        }

        var content = new ByteArrayContent([.. bytes]);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse("application/json");
        return new HttpResponseMessage(status) { Content = content };
    }

    /// <summary>A redirect to Koha's staff interface, which the integration never follows.</summary>
    public static HttpResponseMessage Redirect(HttpStatusCode status = HttpStatusCode.MovedPermanently)
    {
        var response = new HttpResponseMessage(status);
        response.Headers.Location = new Uri("https://koha.test/cgi-bin/koha/mainpage.pl");
        return response;
    }

    /// <summary>A response whose body ends with an I/O error part of the way through, as when the connection drops.</summary>
    public static HttpResponseMessage CutOff(HttpStatusCode status, string start) =>
        new(status)
        {
            Content = new StreamContent(new CutOffStream(start))
        };

    public static Task<HttpResponseMessage> ConnectionFailure() =>
        Task.FromException<HttpResponseMessage>(new HttpRequestException(HttpRequestError.ConnectionError, "Connection refused."));

    private sealed class CutOffStream(string start) : MemoryStream(Encoding.UTF8.GetBytes(start))
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = await base.ReadAsync(buffer, cancellationToken);
            return read > 0 ? read : throw new IOException("The response ended prematurely.");
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }
}
