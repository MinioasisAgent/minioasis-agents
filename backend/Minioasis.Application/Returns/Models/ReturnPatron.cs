using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Returns.Models;

/// <summary>
/// A patron or a reader as the library system holds them in a return (brief 008, part 3, rule 5). A part that the
/// library system does not hold is <c>null</c>.
/// </summary>
public sealed record ReturnPatron(PatronId Id, string? CardNumber, string? FirstName, string? LastName);
