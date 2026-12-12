namespace Minioasis.Application.CatalogueLists.Responses;

/// <summary>
/// The number of the entry that was removed. The route answers 204 without a body.
/// </summary>
public sealed record CatalogueEntryDeletedResponse(string Id);
