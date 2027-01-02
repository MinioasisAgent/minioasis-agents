using Minioasis.Application.Money.Requests;
using Minioasis.Application.Money.Responses;
using Minioasis.Application.Money.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Money.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Money.UseCases;

/// <summary><c>searchDepositsHeld</c> (brief 061, step 4, rule 8, and part 3).</summary>
public sealed class SearchDepositsHeldUseCaseTests
{
    private readonly FakeMoneyGateway log = new();

    /// <summary>
    /// The largest deposit comes first. A patron whose movements add up to 0 is not listed, and one below 0 is, so that
    /// the list adds up to the total of <c>searchMoney</c>.
    /// </summary>
    [Fact]
    public async Task Rule_8_every_patron_whose_movements_do_not_add_up_to_0_is_listed_the_largest_first()
    {
        log.With("2026-01-05T10:00:00+08:00", "DEPOSIT", 50m, 9)
            .With("2026-01-05T10:00:00+08:00", "DEPOSIT", 50m, 7)
            .With("2026-01-06T10:00:00+08:00", "DEPOSIT", 30m, 5)
            .With("2026-01-07T10:00:00+08:00", "FROM_DEPOSIT", 30m, 5)
            .With("2026-01-07T10:00:00+08:00", "DEPOSIT", 80m, 6)
            .With("2026-01-08T10:00:00+08:00", "FROM_DEPOSIT", 20m, 8)
            .With("2026-01-08T10:00:00+08:00", "FROM_DEPOSIT", 0.5m, 6)
            .With("2026-01-08T10:00:00+08:00", "PAYMENT", 999m, 6);
        foreach (var (number, balance) in new[] { (6, 12.5m), (7, -30m), (9, 0m) })
        {
            log.Patrons[number] = balance;
        }

        var page = (await SearchAsync()).Value!;

        Assert.Equal(4, page.Total);
        Assert.Equal(
            [
                new(new MoneyPatronResponse("6", "C6", "Patron 6"), 79.5m, 12.5m),
                new(new MoneyPatronResponse("7", "C7", "Patron 7"), 50m, 0m),
                new(new MoneyPatronResponse("9", "C9", "Patron 9"), 50m, 0m),
                new DepositHeldResponse(new MoneyPatronResponse("8", null, null), -20m, null),
            ],
            page.Deposits);
        var money = await new SearchMoneyUseCase(log, LibraryCalendars.On())
            .ExecuteAsync(new SearchMoneyRequest("2026-12-12", "2026-12-12", 1, 20), TestContext.Current.CancellationToken);
        Assert.Equal(money.Value!.Totals.DepositsHeld, page.Deposits.Sum(deposit => deposit.Held));
    }

    [Fact]
    public async Task Rule_8_the_day_ends_in_the_librarys_time_zone()
    {
        log.With("2026-12-12T15:59:59+00:00", "DEPOSIT", 50m).With("2026-12-12T16:00:00+00:00", "DEPOSIT", 7m);

        Assert.Equal(50m, Assert.Single((await SearchAsync()).Value!.Deposits).Held);
        Assert.Equal("deposits to 2026-12-13T00:00+08:00", log.Calls[0]);
        Assert.Equal(57m, Assert.Single((await SearchAsync("9999-12-31")).Value!.Deposits).Held);
    }

    [Fact]
    public async Task The_patrons_are_read_for_the_page_only_and_not_at_all_past_the_end()
    {
        log.With("2026-01-05T10:00:00+08:00", "DEPOSIT", 50m, 5)
            .With("2026-01-05T10:00:00+08:00", "DEPOSIT", 40m, 6)
            .With("2026-01-05T10:00:00+08:00", "DEPOSIT", 30m, 7);

        var second = (await SearchAsync(page: 2, pageSize: 2)).Value!;
        var past = (await SearchAsync(page: 3, pageSize: 2)).Value!;

        Assert.Equal((3, "7"), (second.Total, Assert.Single(second.Deposits).Patron.Id));
        Assert.Equal(3, past.Total);
        Assert.Empty(past.Deposits);
        Assert.Equal(["patrons 7"], log.Calls.Where(call => call.StartsWith("patrons", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData(null, 1, 20, "invalid_request")]
    [InlineData("2026-13-01", 1, 20, "invalid_request")]
    [InlineData("2026-12-12", null, 20, "invalid_request")]
    [InlineData("2026-12-12", 1, null, "invalid_request")]
    [InlineData("2026-12-12", 0, 20, "money.invalid_page")]
    [InlineData("2026-12-12", 1, 0, "money.invalid_page")]
    public async Task Part_3_a_bad_request_is_refused_without_koha(string? on, int? page, int? pageSize, string code)
    {
        Assert.Equal(code, (await SearchAsync(on, page, pageSize)).Error!.Definition.Code);
        Assert.Empty(log.Calls);
    }

    [Theory]
    [InlineData("deposits")]
    [InlineData("patrons")]
    public async Task A_failure_of_koha_fails_the_list(string call)
    {
        log.With("2026-01-05T10:00:00+08:00", "DEPOSIT", 50m);
        (log.Failure, log.FailingCall) = (KohaFailure.Unavailable(), call);

        await Assert.ThrowsAsync<KohaFailedException>(() => SearchAsync());
    }

    private Task<ApplicationResult<DepositsHeldPageResponse>> SearchAsync(string? on = "2026-12-12", int? page = 1, int? pageSize = 20) =>
        new SearchDepositsHeldUseCase(log, LibraryCalendars.On())
            .ExecuteAsync(new SearchDepositsHeldRequest(on, page, pageSize), TestContext.Current.CancellationToken);
}
