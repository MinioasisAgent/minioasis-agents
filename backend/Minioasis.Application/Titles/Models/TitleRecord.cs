namespace Minioasis.Application.Titles.Models;

/// <summary>
/// A title read for an edit (brief 014, rule 3): its fields as the title's page shows them, and the whole record as the
/// library system returned it. Only the gateway reads <paramref name="Source"/>, so that an edit sends every field that
/// Minioasis does not manage back unchanged.
/// </summary>
/// <param name="Fields">The fields of brief 013, rule 8.</param>
/// <param name="Source">The record, in the library system's own format.</param>
public sealed record TitleRecord(StoredTitle Fields, string Source);
