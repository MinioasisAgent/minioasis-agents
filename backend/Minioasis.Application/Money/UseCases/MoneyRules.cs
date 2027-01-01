using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Money.Abstractions;
using Minioasis.Application.Money.Models;
using Minioasis.Application.Money.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using System.Globalization;

namespace Minioasis.Application.Money.UseCases;

/// <summary>
/// The rules that the two searches of the page "Money" share (brief 061, part 3): how an entry changes the cash and the
/// deposit held, the days of the library, the paging, and the patrons of a page.
/// </summary>
internal static class MoneyRules
{
    /// <summary>The kind of an entry, as the Fines tab names it.</summary>
    public static string Kind(LoggedMoneyEntry entry) =>
        MoneyEntryTypes.Charges.Contains(entry.Type) ? FinesRules.ChargeKind(entry.Type) : FinesRules.CreditKind(entry.Type);

    /// <summary>How the entry changes the cash, with its sign, and 0 for a type that moves none (part 3, "New types in Koha").</summary>
    public static decimal Cash(LoggedMoneyEntry entry) => entry.Type switch
    {
        CreditTypes.Payment or CreditTypes.HandBackReversed => Amount(entry),
        DebitTypes.DepositOut or DebitTypes.PaymentReversed => -Amount(entry),
        _ => 0m,
    };

    /// <summary>How the entry changes the deposit held, with its sign, and 0 for a type that does not (rule 8).</summary>
    public static decimal Deposit(LoggedMoneyEntry entry) => entry.Type switch
    {
        DebitTypes.Deposit => Amount(entry),
        CreditTypes.FromDeposit => -Amount(entry),
        _ => 0m,
    };

    /// <summary>
    /// The amount, rounded to two decimal places before it is added, so that every total is the sum of what the lists
    /// show.
    /// </summary>
    public static decimal Amount(LoggedMoneyEntry entry) => FinesRules.Round(entry.Amount);

    /// <summary>Whether <paramref name="text"/> is a date <c>YYYY-MM-DD</c>.</summary>
    public static bool TryReadDay(string? text, out DateOnly day) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day);

    /// <summary>
    /// The first moment of the day in the library's time zone (rule 8), or <c>null</c> for the first day that a date can
    /// name, before which no entry lies and whose moment may not be one that can be written.
    /// </summary>
    public static DateTimeOffset? StartOf(LibraryCalendar calendar, DateOnly day) =>
        day > DateOnly.MinValue ? calendar.StartOf(day) : null;

    /// <summary>The first moment after the day, or <c>null</c> for the last day that a date can name, as <see cref="StartOf"/>.</summary>
    public static DateTimeOffset? EndOf(LibraryCalendar calendar, DateOnly day) =>
        day < DateOnly.MaxValue ? calendar.StartOf(day.AddDays(1)) : null;

    /// <summary>
    /// The entries of <paramref name="page"/>, none when it lies past the end. Koha cannot page these lists, because the
    /// totals and the order of the deposits need every entry (decision 6).
    /// </summary>
    public static List<T> PageOf<T>(IReadOnlyList<T> all, ListPage page)
    {
        var skipped = (page.Number - 1L) * page.Size;
        return skipped >= all.Count ? [] : [.. all.Skip((int)skipped).Take(page.Size)];
    }

    /// <summary>
    /// Reads the patrons of the distinct numbers among <paramref name="numbers"/> with one read, or makes no read when
    /// there are none. Returns them by number; a deleted patron is absent.
    /// </summary>
    public static async Task<IReadOnlyDictionary<int, MoneyPerson>> ReadPatronsAsync(
        IMoneyGateway gateway,
        IEnumerable<int> numbers,
        CancellationToken cancellationToken)
    {
        List<int> distinct = [.. numbers.Distinct()];
        return distinct.Count == 0
            ? new Dictionary<int, MoneyPerson>()
            : (await gateway.ReadPatronsAsync(distinct, cancellationToken)).ToDictionary(person => person.Patron.Number);
    }

    public static MoneyPatronResponse Patron(int number, MoneyPerson? person) =>
        new(number.ToString(CultureInfo.InvariantCulture), person?.Patron.CardNumber, person?.Patron.Name);

    public static ApplicationResult<TResponse> Failure<TResponse>(ApplicationErrorDefinition definition)
        where TResponse : class =>
        ApplicationResult<TResponse>.Failure(new ApplicationError(definition, new Dictionary<string, string>()));
}
