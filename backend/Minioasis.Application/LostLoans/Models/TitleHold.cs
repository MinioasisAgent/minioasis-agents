namespace Minioasis.Application.LostLoans.Models;

/// <summary>
/// One current hold of a title, as far as rule 4 of brief 039 needs it.
/// </summary>
/// <param name="Status">
/// The library system's state: <c>null</c> while the hold waits for a copy, and a value once a copy is set aside for it.
/// </param>
/// <param name="Suspended">Whether the hold is suspended.</param>
public sealed record TitleHold(string? Status, bool Suspended);
