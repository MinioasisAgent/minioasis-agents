using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Reservations.Requests;
using System.Text.Json;

namespace Minioasis.Api.Reservations.Requests;

/// <summary>
/// Converts the route value and the body of <c>placeReservation</c> into the request of the use case (brief 023, part
/// 3). It decides nothing about the title id: Application checks it (CD-002).
/// </summary>
internal static class JsonPlaceReservationRequestMapper
{
    /// <summary>
    /// Reads the body. A content type that is not <c>application/json</c>, a body that is not a JSON object, and a
    /// <c>titleId</c> that is missing or not a string give a request without a title id. A string that cannot be read
    /// as text is not a string either. Other properties are ignored.
    /// </summary>
    public static async Task<PlaceReservationRequest> ReadAsync(string patronId, HttpRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var malformed = new PlaceReservationRequest(patronId, TitleId: null);
        if (!JsonRequestBody.IsJson(request.ContentType))
        {
            return malformed;
        }

        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            return malformed;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !JsonRequestBody.ReadableProperties(document.RootElement).TryGetValue("titleId", out var titleId)
                || titleId.ValueKind != JsonValueKind.String)
            {
                return malformed;
            }

            try
            {
                return new PlaceReservationRequest(patronId, titleId.GetString());
            }
            catch (InvalidOperationException)
            {
                return malformed;
            }
        }
    }
}
