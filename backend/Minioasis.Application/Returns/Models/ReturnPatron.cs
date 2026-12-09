using Minioasis.Application.Members.Models;

namespace Minioasis.Application.Returns.Models;

/// <summary>
/// A member or a reader as the library system holds them in a return (brief 008, part 3, rule 5). A part that the
/// library system does not hold is <c>null</c>.
/// </summary>
public sealed record ReturnPatron(MemberId Id, string? CardNumber, string? FirstName, string? LastName);
