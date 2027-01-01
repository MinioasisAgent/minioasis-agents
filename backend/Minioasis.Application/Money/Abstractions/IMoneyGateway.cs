using Minioasis.Application.Money.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;

namespace Minioasis.Application.Money.Abstractions;

/// <summary>
/// Reads the money entries of every patron from the library system's log, and the patrons that a page of them names
/// (brief 061, part 3). An entry that cannot be read fails the whole read and is never left out. A failure of Koha is
/// thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
/// <see cref="OperationCanceledException"/>.
/// </summary>
public interface IMoneyGateway
{
    /// <summary>
    /// Returns every entry of the types <see cref="MoneyEntryTypes.DepositMovements"/> before <paramref name="before"/>,
    /// from the first one, and every entry of <see cref="MoneyEntryTypes.All"/> from <paramref name="since"/>, included, and
    /// before <paramref name="before"/>; each entry once, and the oldest first.
    /// </summary>
    /// <param name="since">The first moment of the period, or <c>null</c> for no first moment.</param>
    /// <param name="before">The moment that ends the period, not included, or <c>null</c> for no end.</param>
    Task<IReadOnlyList<LoggedMoneyEntry>> ReadEntriesAsync(
        DateTimeOffset? since,
        DateTimeOffset? before,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns every entry of the types <see cref="MoneyEntryTypes.DepositMovements"/> before <paramref name="before"/>, or
    /// every one when it is <c>null</c>, each once, and the oldest first.
    /// </summary>
    Task<IReadOnlyList<LoggedMoneyEntry>> ReadDepositMovementsAsync(DateTimeOffset? before, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the patrons among <paramref name="numbers"/> that the library system still holds, in no set order.
    /// <paramref name="numbers"/> holds from 1 to <see cref="ListPage.MaximumSize"/> distinct positive numbers.
    /// </summary>
    Task<IReadOnlyList<MoneyPerson>> ReadPatronsAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken);
}
