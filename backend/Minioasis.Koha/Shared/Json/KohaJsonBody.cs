using System.Text.Json;

namespace Minioasis.Koha.Shared.Json;

/// <summary>
/// Reads the body of a Koha answer that an adapter parses by hand.
/// </summary>
internal static class KohaJsonBody
{
    /// <summary>
    /// The body as JSON, or <c>null</c> when it is not JSON. The deadline handler has already buffered it. The bytes
    /// are parsed as they are, and not decoded to text first, so that bytes which are not valid UTF-8 make the read of
    /// that string fail instead of turning into replacement characters that staff would see as Koha's data.
    /// </summary>
    public static async Task<JsonDocument?> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(response);

        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        try
        {
            return await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
