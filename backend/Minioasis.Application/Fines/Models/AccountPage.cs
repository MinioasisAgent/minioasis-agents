namespace Minioasis.Application.Fines.Models;

/// <summary>
/// One page of a patron's charges or credits, in the library system's order, and the number of all of them.
/// </summary>
public sealed record AccountPage<TEntry>(int Total, IReadOnlyList<TEntry> Entries);
