using Minioasis.Application.Fines.Models;
using Minioasis.Application.Money.Abstractions;
using Minioasis.Application.Money.Errors;
using Minioasis.Application.Money.Models;
using Minioasis.Application.Money.Requests;
using Minioasis.Application.Money.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Money.UseCases;

/// <summary>
/// Lists one page of the money entries of a period, newest first, with the totals of the whole period and the deposits
/// held at its end (<c>searchMoney</c>, brief 061, rules 7 to 9). The patrons are read for the entries of the page only.
/// When a read fails, nothing is returned in part.
/// </summary>
public sealed class SearchMoneyUseCase(IMoneyGateway gateway, LibraryCalendar calendar) : IUseCase<SearchMoneyRequest, MoneyPageResponse>
{
    public async Task<ApplicationResult<MoneyPageResponse>> ExecuteAsync(
        SearchMoneyRequest request,
        CancellationToken cancellationToken)
    {
        if (!MoneyRules.TryReadDay(request.From, out var from)
            || !MoneyRules.TryReadDay(request.To, out var to)
            || request.Page is not { } pageNumber
            || request.PageSize is not { } pageSize)
        {
            return MoneyRules.Failure<MoneyPageResponse>(RequestErrorDefinitions.InvalidRequest);
        }

        if (!ListPage.TryCreate(pageNumber, pageSize, out var page))
        {
            return MoneyRules.Failure<MoneyPageResponse>(MoneyErrorDefinitions.InvalidPage);
        }

        if (from > to)
        {
            return MoneyRules.Failure<MoneyPageResponse>(MoneyErrorDefinitions.InvalidDateRange);
        }

        var since = MoneyRules.StartOf(calendar, from);
        var read = await gateway.ReadEntriesAsync(since, MoneyRules.EndOf(calendar, to), cancellationToken);

        // The deposit movements before the period count only in the deposits held.
        List<LoggedMoneyEntry> period = [.. read.Where(entry => since is null || entry.At >= since).Reverse()];
        var totals = Totals(period, depositsHeld: read.Sum(MoneyRules.Deposit));

        var shown = MoneyRules.PageOf(period, page);
        var patrons = await MoneyRules.ReadPatronsAsync(gateway, shown.Select(entry => entry.PatronNumber), cancellationToken);
        return ApplicationResult<MoneyPageResponse>.Success(new MoneyPageResponse(
            totals,
            period.Count,
            [
                .. shown.Select(entry => new MoneyEntryResponse(
                    entry.At,
                    MoneyRules.Kind(entry),
                    MoneyRules.Amount(entry),
                    MoneyRules.Cash(entry),
                    MoneyRules.Deposit(entry),
                    MoneyRules.Patron(entry.PatronNumber, patrons.GetValueOrDefault(entry.PatronNumber)))),
            ]));
    }

    /// <summary>Rule 9: each total is the sum of one type minus the sum of the type that reverses it.</summary>
    private static MoneyTotalsResponse Totals(IReadOnlyList<LoggedMoneyEntry> period, decimal depositsHeld)
    {
        var sums = period.GroupBy(entry => entry.Type).ToDictionary(group => group.Key, group => group.Sum(MoneyRules.Amount));
        var received = Net(CreditTypes.Payment, DebitTypes.PaymentReversed);
        var handedBack = Net(DebitTypes.DepositOut, CreditTypes.HandBackReversed);
        return new MoneyTotalsResponse(
            received,
            handedBack,
            Cash: received - handedBack,
            Donated: Net(DebitTypes.Donation, CreditTypes.DonationReversed),
            Kept: Net(DebitTypes.DepositKept, CreditTypes.KeptReversed),
            Waived: Net(CreditTypes.Waiver, DebitTypes.WaiverReversed),
            depositsHeld);

        decimal Net(string type, string reversal) => sums.GetValueOrDefault(type) - sums.GetValueOrDefault(reversal);
    }
}
