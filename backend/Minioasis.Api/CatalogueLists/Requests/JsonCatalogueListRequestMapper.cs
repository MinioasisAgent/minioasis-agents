using Minioasis.Api.Shared.Requests;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Requests;
using System.Text.Json;

namespace Minioasis.Api.CatalogueLists.Requests;

/// <summary>
/// Converts the bodies of the search and add routes of brief 026, part 3, and brief 032, part 3, into the requests of their use cases. It
/// decides nothing about the values: Application removes the white space and checks every rule (CD-002).
/// </summary>
internal static class JsonCatalogueListRequestMapper
{
    /// <summary>
    /// Reads the body of a search as <see cref="JsonSearchRequestBody"/> does; a body that it refuses gives
    /// <see cref="SearchCatalogueListRequest.Malformed(CatalogueList)"/>.
    /// </summary>
    public static async Task<SearchCatalogueListRequest> ReadSearchAsync(
        CatalogueList list,
        HttpRequest request,
        CancellationToken cancellationToken) =>
        await JsonSearchRequestBody.ReadAsync(request, advancedNames: null, cancellationToken) is { } body
            ? new SearchCatalogueListRequest(list, body.Text, body.Page, body.PageSize)
            : SearchCatalogueListRequest.Malformed(list);

    /// <summary>
    /// Reads the body <c>{"name": "…"}</c>. A content type that is not <c>application/json</c>, a body that is not a
    /// JSON object, and a <c>name</c> that is missing, <c>null</c>, or not a string give a request without a name. A
    /// string that cannot be read as text, because it holds an unpaired surrogate escape or bytes that are not valid
    /// UTF-8, is not a string either. Other properties are ignored, as in the bodies of brief 003.
    /// </summary>
    public static async Task<AddCatalogueEntryRequest> ReadAddAsync(
        CatalogueList list,
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!JsonRequestBody.IsJson(request.ContentType))
        {
            return new AddCatalogueEntryRequest(list, null);
        }

        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            return new AddCatalogueEntryRequest(list, null);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !JsonRequestBody.ReadableProperties(document.RootElement).TryGetValue("name", out var name)
                || name.ValueKind != JsonValueKind.String)
            {
                return new AddCatalogueEntryRequest(list, null);
            }

            try
            {
                return new AddCatalogueEntryRequest(list, name.GetString());
            }
            catch (InvalidOperationException)
            {
                return new AddCatalogueEntryRequest(list, null);
            }
        }
    }
}
