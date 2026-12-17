namespace Minioasis.Api.CatalogueLists.Requests;

/// <summary>
/// The body <c>{"name": "…"}</c> of an add or a rename, the contract's <c>NewCatalogueEntry</c> (brief 026, part 3;
/// brief 033, part 3). Application removes the white space and checks the name (CD-002).
/// </summary>
internal sealed record CatalogueEntryRequestBody(string? Name);
