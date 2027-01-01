using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Money.Abstractions;
using Minioasis.Application.Money.Errors;
using Minioasis.Application.Money.Requests;
using Minioasis.Application.Money.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Money.UseCases;

/// <summary>
/// Lists one page of the deposits held at the end of a day, the largest first and then the lowest patron number first,
/// with what each patron owes today (<c>searchDepositsHeld</c>, brief 061, rules 7 and 8). Every patron whose deposit
/// movements do not add up to 0 is listed, also one below 0, so that the list adds up to the total of
/// <see cref="SearchMoneyUseCase"/>. The patrons are read for the page only.
/// </summary>
public sealed class SearchDepositsHeldUseCase(IMoneyGateway gateway, LibraryCalendar calendar)
    : IUseCase<SearchDepositsHeldRequest, DepositsHeldPageResponse>
{
    public async Task<ApplicationResult<DepositsHeldPageResponse>> ExecuteAsync(
        SearchDepositsHeldRequest request,
        CancellationToken cancellationToken)
    {
        if (!MoneyRules.TryReadDay(request.On, out var on)
            || request.Page is not { } pageNumber
            || request.PageSize is not { } pageSize)
        {
            return MoneyRules.Failure<DepositsHeldPageResponse>(RequestErrorDefinitions.InvalidRequest);
        }

        if (!ListPage.TryCreate(pageNumber, pageSize, out var page))
        {
            return MoneyRules.Failure<DepositsHeldPageResponse>(MoneyErrorDefinitions.InvalidPage);
        }

        var movements = await gateway.ReadDepositMovementsAsync(MoneyRules.EndOf(calendar, on), cancellationToken);
        List<(int PatronNumber, decimal Held)> deposits =
        [
            .. movements
                .GroupBy(entry => entry.PatronNumber)
                .Select(group => (PatronNumber: group.Key, Held: group.Sum(MoneyRules.Deposit)))
                .Where(deposit => deposit.Held != 0m)
                .OrderByDescending(deposit => deposit.Held)
                .ThenBy(deposit => deposit.PatronNumber),
        ];

        var shown = MoneyRules.PageOf(deposits, page);
        var patrons = await MoneyRules.ReadPatronsAsync(gateway, shown.Select(deposit => deposit.PatronNumber), cancellationToken);
        return ApplicationResult<DepositsHeldPageResponse>.Success(new DepositsHeldPageResponse(
            deposits.Count,
            [
                .. shown.Select(deposit =>
                {
                    var person = patrons.GetValueOrDefault(deposit.PatronNumber);
                    return new DepositHeldResponse(
                        MoneyRules.Patron(deposit.PatronNumber, person),
                        deposit.Held,
                        person is null ? null : Math.Max(FinesRules.Round(person.Balance), 0m));
                }),
            ]));
    }
}
