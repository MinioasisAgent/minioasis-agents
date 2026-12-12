namespace Minioasis.Api.Shared.Requests;

/// <summary>
/// A search body as <see cref="JsonSearchRequestBody"/> read it: the text, the page, the page size, and the fields of
/// <c>advanced</c> by name, or <c>null</c> when <c>advanced</c> is missing or <c>null</c>.
/// </summary>
internal sealed record SearchRequestBody(string Text, int Page, int PageSize, IReadOnlyDictionary<string, string?>? Advanced);
