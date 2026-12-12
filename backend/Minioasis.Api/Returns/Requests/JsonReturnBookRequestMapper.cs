using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Returns.Requests;

namespace Minioasis.Api.Returns.Requests;

/// <summary>
/// Converts the body of <c>returnBook</c> into the request of the use case (brief 008, part 3), reading the body as
/// <see cref="JsonBarcodeBody"/> says.
/// </summary>
internal static class JsonReturnBookRequestMapper
{
    public static async Task<ReturnBookRequest> ReadAsync(HttpRequest request, CancellationToken cancellationToken) =>
        new(await JsonBarcodeBody.ReadBarcodeAsync(request, cancellationToken));
}
