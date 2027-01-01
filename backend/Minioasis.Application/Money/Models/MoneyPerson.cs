using Minioasis.Application.History.Models;

namespace Minioasis.Application.Money.Models;

/// <summary>
/// A patron that the library system holds, and the patron's balance: what the patron owes, less any credit, so it can
/// be below 0; not rounded (brief 061, part 3).
/// </summary>
public sealed record MoneyPerson(HistoryPerson Patron, decimal Balance);
