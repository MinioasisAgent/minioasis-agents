using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Loans.Requests;

namespace Minioasis.Api.Loans.Requests;

/// <summary>
/// Converts the route value and the body of <c>checkOutBook</c> into the request of the use case (brief 007, part 3),
/// reading the body as <see cref="JsonBarcodeBody"/> says.
/// </summary>
internal static class JsonCheckOutBookRequestMapper
{
    public static async Task<CheckOutBookRequest> ReadAsync(string patronId, HttpRequest request, CancellationToken cancellationToken) =>
        new(patronId, await JsonBarcodeBody.ReadBarcodeAsync(request, cancellationToken));
}
