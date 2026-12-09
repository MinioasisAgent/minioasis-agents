namespace Minioasis.Application.Returns.Responses;

/// <summary>
/// A member or a reader in a return (brief 008, part 3, rule 5): the Koha number as a decimal string, the card number
/// as Koha holds it, and the name.
/// </summary>
public sealed record ReturnPersonResponse(string Id, string? CardNumber, string Name);
