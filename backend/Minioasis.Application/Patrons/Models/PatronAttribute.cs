namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// One attribute of a patron, as the library system holds it: the code of its type and its value.
/// </summary>
public sealed record PatronAttribute(string Type, string Value);
